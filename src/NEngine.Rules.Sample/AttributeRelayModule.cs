using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Sample;

public enum AttributeSampleOperation : byte { SetBase, AddDynamic, ChangeDynamic, RemoveDynamic }

/// <summary>Sample: admitted slots, owned attributes/handles, settled cross-module messages and fork.</summary>
public sealed class AttributeRelayFactory(ModuleId id, ModuleId receiver, AttributeProgram program,
    int inputSlot, int outputSlot, int initialEntities) : IModuleFactory
{
    public ModuleId Id => id;
    public ISimulationModule Create() =>
        new AttributeRelayModule(receiver, program, inputSlot, outputSlot, initialEntities);
}

internal readonly record struct RelayRow(DynamicModifierHandle Handle, bool Changed);
internal sealed class RelayCodec : IRowCodec<RelayRow>
{
    public void Write(StateWriter writer, in RelayRow row)
    {
        writer.Int32(row.Handle.Index);
        writer.Int64(row.Handle.Generation);
        writer.Int32(row.Changed ? 1 : 0);
    }
}

internal sealed class AttributeRelayModule(ModuleId receiver, AttributeProgram program,
    int inputSlot, int outputSlot, int initialEntities) : ISimulationModule
{
    private AttributeTableWriter attributes = null!;
    private TableWriter<RelayRow> handles = null!;

    public void Initialize(ModuleContext context)
    {
        attributes = context.CreateAttributeTable();
        handles = context.CreateTable(new RelayCodec());
        for (var i = 0; i < initialEntities; i++) attributes.Attach(new EntityId(i, 0), program);
    }

    public void Bind(ModuleContext context) { }
    public void Apply(in DeferredCommand command, ModuleContext context) { }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var row = handles.Read(entity);
        switch ((AttributeSampleOperation)item.Data.Code)
        {
            case AttributeSampleOperation.SetBase: attributes.SetBase(entity, inputSlot, item.Data.Value); break;
            case AttributeSampleOperation.AddDynamic:
                row = row with { Handle = attributes.AddDynamic(entity, outputSlot, "sample.external",
                    ModifierOperation.ModAdd, false, 0, item.Data.Value) };
                break;
            case AttributeSampleOperation.ChangeDynamic:
                attributes.SetDynamicValue(entity, row.Handle, item.Data.Value); break;
            case AttributeSampleOperation.RemoveDynamic: attributes.RemoveDynamic(entity, row.Handle); break;
        }
        handles.Write(entity, row with { Changed = true });
    }

    public void Settle(ModuleContext context)
    {
        // Small contract sample, not a performance baseline. The work flags are checkpointed table state.
        for (var i = 0; i < initialEntities; i++)
        {
            var entity = new EntityId(i, 0);
            if (!handles.Read(entity).Changed) continue;
            context.Send(receiver, new(entity, entity, EntityId.None, 0, 0, attributes.Get(entity, outputSlot)));
            handles.Write(entity, handles.Read(entity) with { Changed = false });
        }
    }
}
