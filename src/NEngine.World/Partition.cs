using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Kernel.Runtime;

namespace NEngine.World;

/// <summary>One star system: its kernel simulation plus world state (identity, control, inventory, jobs).
/// Single writer. Everything that changes state happens inside <see cref="AdvanceTo"/>, in a fixed order:
/// queued commands first, then mail arrivals and service-job completions by time (mail before jobs at equal
/// times, each by sequence), with the kernel advanced to each of those times, then to the target.</summary>
public sealed class Partition : IPartitionContext
{
    private readonly World world;
    private readonly IPartitionRules rules;
    private readonly IVisibility visibility;
    private SortedDictionary<GlobalId, EntityId> locals = new();
    private Dictionary<EntityId, GlobalId> globals = new();
    private SortedDictionary<GlobalId, Control> controls = new();
    private SortedDictionary<(long EndUs, long Id), ServiceJob> jobs = new();
    private List<(long Sequence, Command Command)> pending = [];
    private List<Mail> inbox = [];
    private long nextCommand, nextJob;

    internal Partition(World world, PartitionId id, IPartitionSimulation simulation, IPartitionRules rules,
        IVisibility? visibility, ISupplyPolicy? supply)
    {
        this.world = world;
        this.rules = rules;
        this.visibility = visibility ?? AllVisible.Instance;
        Id = id;
        Simulation = simulation;
        Supply = supply ?? UnlimitedSupply.Instance;
    }

    public PartitionId Id { get; }
    public long TimeUs => Simulation.TimeUs;
    public IPartitionSimulation Simulation { get; }
    public Affiliation Affiliation => world.Affiliation;
    public Inventory Inventory { get; private set; } = new();
    public ISupplyPolicy Supply { get; }
    internal List<Mail> Outbox { get; } = [];
    internal IEnumerable<GlobalId> Mapped => locals.Keys;

    /// <summary>Queues a command for the next boundary. Control is checked now for feedback and again when
    /// applied, so a takeover in between wins.</summary>
    public CommandResult Submit(Command command)
    {
        var check = Check(command);
        if (check == CommandResult.Queued) pending.Add((nextCommand++, command));
        return check;
    }

    public object Observe(PartyId observer)
    {
        var visible = new SortedSet<GlobalId>(visibility.Visible(this, observer));
        foreach (var (id, control) in controls)
            if (control.Controller == observer || control.Owner == observer) visible.Add(id);
        visible.RemoveWhere(id => !locals.ContainsKey(id));
        return rules.Observe(this, observer, [.. visible]);
    }

    public void AdvanceTo(long timeUs)
    {
        if (timeUs < TimeUs) throw new ArgumentOutOfRangeException(nameof(timeUs));
        var commands = pending;
        pending = [];
        foreach (var (_, command) in commands.OrderBy(c => c.Command.Issuer).ThenBy(c => c.Sequence))
        {
            if (Check(command) != CommandResult.Queued) continue; // control changed since submit
            if (rules.Translate(this, command) is { Count: > 0 } seeds && !Simulation.Enqueue(seeds))
                throw new InvalidOperationException($"partition {Id.Value}: kernel event queue full");
        }
        while (true)
        {
            var mail = inbox.Count == 0 ? null : inbox.MinBy(m => (m.ArriveUs, m.Sequence));
            var job = jobs.Count == 0 ? null : jobs.First().Value;
            var mailDue = mail is not null && mail.ArriveUs <= timeUs;
            var jobDue = job is not null && job.EndUs <= timeUs;
            if (!mailDue && !jobDue) break;
            if (mailDue && (!jobDue || mail!.ArriveUs <= job!.EndUs))
            {
                inbox.Remove(mail!);
                Simulation.AdvanceTo(Math.Max(mail!.ArriveUs, TimeUs));
                rules.Receive(this, mail);
            }
            else
            {
                jobs.Remove((job!.EndUs, job.Id));
                Simulation.AdvanceTo(Math.Max(job.EndUs, TimeUs));
                rules.Complete(this, job);
            }
        }
        Simulation.AdvanceTo(timeUs);
    }

    internal void Deliver(Mail mail) => inbox.Add(mail);

    private CommandResult Check(Command command)
    {
        if (!locals.ContainsKey(command.Subject)) return CommandResult.UnknownSubject;
        var control = ControlOf(command.Subject);
        return control.Controller == command.Issuer || world.IsDirector(command.Issuer)
            ? CommandResult.Queued : CommandResult.NotController;
    }

    public bool TryLocal(GlobalId id, out EntityId local) => locals.TryGetValue(id, out local);
    public GlobalId Global(EntityId local) => globals.TryGetValue(local, out var id) ? id : GlobalId.None;

    public void Map(GlobalId id, EntityId local)
    {
        if (locals.ContainsKey(id) || globals.ContainsKey(local))
            throw new InvalidOperationException($"{id} or entity {local.Index} already mapped");
        locals[id] = local;
        globals[local] = id;
    }

    public void Unmap(GlobalId id)
    {
        if (locals.Remove(id, out var local)) globals.Remove(local);
        controls.Remove(id);
    }

    public Control ControlOf(GlobalId id) => controls.TryGetValue(id, out var c) ? c : default;
    public void SetControl(GlobalId id, Control control) => controls[id] = control;

    public long Schedule(int kind, PartyId requester, GlobalId subject, long durationUs, long a = 0, long b = 0,
        double value = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(durationUs);
        var job = new ServiceJob(nextJob++, kind, requester, subject, TimeUs, checked(TimeUs + durationUs), a, b,
            value);
        jobs.Add((job.EndUs, job.Id), job);
        return job.Id;
    }

    public void Send(PartitionId to, GlobalId subject, long arriveUs, int kind, long a = 0, long b = 0,
        double value = 0)
    {
        if (arriveUs < TimeUs) throw new ArgumentOutOfRangeException(nameof(arriveUs));
        Outbox.Add(new(Id, to, 0, subject, arriveUs, kind, a, b, value));
    }

    public GlobalId NewGlobalId() => world.NewGlobalId();

    // Copy the outgoing list so later sends and boundary drains cannot change this checkpoint.
    internal PartitionSnapshot Capture() => new(Simulation.Capture(), new(locals), new(globals), new(controls),
        new(jobs), [.. pending], [.. inbox], [.. Outbox], Inventory.Copy(), nextCommand, nextJob);

    internal void Restore(PartitionSnapshot s)
    {
        Simulation.Restore(s.Simulation);
        locals = new(s.Locals);
        globals = new(s.Globals);
        controls = new(s.Controls);
        jobs = new(s.Jobs);
        pending = [.. s.Pending];
        inbox = [.. s.Inbox];
        Inventory = s.Inventory.Copy();
        nextCommand = s.NextCommand;
        nextJob = s.NextJob;
        // Replace later mail; AddRange keeps the checkpoint reusable after the next boundary drains it.
        Outbox.Clear();
        Outbox.AddRange(s.Outbox);
    }

    internal void Hash(CanonicalWriter w)
    {
        w.Int(Id.Value);
        w.Text(Simulation.StateHash());
        // Counts delimit fixed-width rows, including empty collections, in the format's field order.
        w.Int(locals.Count);
        foreach (var (id, local) in locals)
        {
            w.Long(id.Value);
            w.Int(local.Index);
            w.Int(local.Generation);
        }
        w.Int(controls.Count);
        foreach (var (id, c) in controls)
        {
            w.Long(id.Value);
            w.Int(c.Owner.Value);
            w.Int(c.Controller.Value);
            w.Int((int)c.Source);
        }
        w.Int(Inventory.All().Count());
        foreach (var (container, type, q) in Inventory.All())
        {
            w.Long(container.Value);
            w.Int(type);
            w.Long(q);
        }
        w.Int(jobs.Count);
        foreach (var job in jobs.Values)
        {
            w.Long(job.Id);
            w.Int(job.Kind);
            w.Int(job.Requester.Value);
            w.Long(job.Subject.Value);
            w.Long(job.StartUs);
            w.Long(job.EndUs);
            w.Long(job.A);
            w.Long(job.B);
            w.Double(job.Value);
        }
        w.Int(pending.Count);
        foreach (var (sequence, c) in pending)
        {
            w.Long(sequence);
            w.Int(c.Issuer.Value);
            w.Long(c.Subject.Value);
            w.Int(c.Code);
            w.Long(c.Target.Value);
            w.Long(c.A);
            w.Long(c.B);
            w.Double(c.Value);
        }
        w.Int(inbox.Count);
        foreach (var m in inbox)
        {
            w.Int(m.From.Value);
            w.Long(m.Sequence);
            w.Long(m.Subject.Value);
            w.Long(m.ArriveUs);
            w.Int(m.Kind);
            w.Long(m.A);
            w.Long(m.B);
            w.Double(m.Value);
        }
        w.Long(nextCommand);
        w.Long(nextJob);
        HashOutbox(w);
    }

    private void HashOutbox(CanonicalWriter w)
    {
        // Frame the queue and retain send order: the world assigns sequences in this order.
        w.Int(Outbox.Count);
        foreach (var mail in Outbox)
        {
            w.Int(mail.From.Value);
            w.Int(mail.To.Value);
            w.Long(mail.Sequence);
            w.Long(mail.Subject.Value);
            w.Long(mail.ArriveUs);
            w.Int(mail.Kind);
            w.Long(mail.A);
            w.Long(mail.B);
            w.Double(mail.Value);
        }
    }
}

internal sealed record PartitionSnapshot(object Simulation, SortedDictionary<GlobalId, EntityId> Locals,
    Dictionary<EntityId, GlobalId> Globals, SortedDictionary<GlobalId, Control> Controls,
    SortedDictionary<(long, long), ServiceJob> Jobs, List<(long, Command)> Pending, List<Mail> Inbox, List<Mail> Outbox,
    Inventory Inventory, long NextCommand, long NextJob);
