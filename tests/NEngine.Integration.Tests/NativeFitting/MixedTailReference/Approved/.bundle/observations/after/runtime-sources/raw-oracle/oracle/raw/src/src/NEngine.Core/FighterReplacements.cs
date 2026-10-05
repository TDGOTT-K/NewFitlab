namespace NEngine.Core;

public sealed record FighterReplacementReservation(int Slot,string LostMemberId,string ReplacementMemberId);
public sealed record NativeFighterReplacementExperiment(string Policy,List<string> ReserveMemberIds,long TimePerMemberUs);

/// <summary>Finite, named, same-type spare bodies assigned to lost squadron slots during service.</summary>
public static class FighterReplacementSystem
{
    public const string Policy="finite_named_spares_serial_service_experiment_v1";
    public static void ValidateSettings(FighterSettings settings){
        var reserves=settings.ReserveMembers;
        if(reserves is null||reserves.Count>1000||reserves.Any(m=>m is null||string.IsNullOrWhiteSpace(m.Id)||m.Id.Length>80||m.Defense is null||m.ShieldRecharge is not null)
            ||settings.Members.Concat(reserves).Select(m=>m.Id).Distinct().Count()!=settings.Members.Count+reserves.Count
            ||reserves.Count>0&&settings.Service?.ReplacementTimePerMemberUs is null)
            throw new EngineException("FIGHTER_REPLACEMENT_DEFINITION","Distinct named reserve members and explicit service replacement time required.");
        var full=settings.Members[0].Defense with{Layers=settings.Members[0].Defense.Layers.Select(l=>l with{Hitpoints=l.Capacity}).ToList()};
        foreach(var m in reserves){
            LayeredDamage.Validate(m.Defense);
            if(Wire.Hash(m.Defense)!=Wire.Hash(full))throw new EngineException("FIGHTER_REPLACEMENT_DEFINITION","Spare bodies must be full same-definition members.");
        }
    }
    public static List<FighterReplacementReservation> Reserve(List<FighterMember> members,IReadOnlyList<string> stock){
        var lost=members.Select((m,i)=>(Member:m,Slot:i)).Where(x=>x.Member.Defense.Destroyed).Take(stock.Count).ToArray();
        return lost.Select((x,i)=>new FighterReplacementReservation(x.Slot,x.Member.Id,stock[i])).ToList();
    }
    public static List<string> Available(WorldState world,ShipState ship,long beforeSequence=long.MaxValue){
        var consumed=world.FighterServices.Where(r=>r.SquadronId==ship.Id&&r.StartSequence<beforeSequence
            &&(r.Status=="completed"||r.Status=="pending"||r.Status=="cancelled"&&r.EndSequence>=beforeSequence))
            .SelectMany(r=>r.Replacements.Select(x=>x.ReplacementMemberId)).ToHashSet(StringComparer.Ordinal);
        return ship.Fighter!.Settings.ReserveMembers.Select(m=>m.Id).Where(id=>!consumed.Contains(id)).ToList();
    }
    public static List<FighterMember> Apply(ShipState ship,List<FighterMember> members,List<FighterReplacementReservation> replacements,long timeUs){
        var output=members.ToList();
        foreach(var replacement in replacements){
            if(replacement.Slot<0||replacement.Slot>=members.Count||members[replacement.Slot].Id!=replacement.LostMemberId||!members[replacement.Slot].Defense.Destroyed)
                throw new EngineException("CHECKPOINT_FIGHTER_REPLACEMENT","Replacement must occupy its reserved dead slot.");
            var template=ship.Fighter!.Settings.ReserveMembers.SingleOrDefault(m=>m.Id==replacement.ReplacementMemberId)
                ??throw new EngineException("CHECKPOINT_FIGHTER_REPLACEMENT","Named spare body is missing.");
            var member=Wire.Clone(template);
            if(ship.Fighter.Settings.MemberShieldRecharge is {} baseline){
                var current=members.First(m=>!m.Defense.Destroyed).ShieldRecharge!;
                member=member with{Defense=member.Defense with{Layers=member.Defense.Layers.Select((l,i)=>i==0?l with{Capacity=current.Capacity,Hitpoints=current.Capacity}:l).ToList()},
                    ShieldRecharge=new(baseline,current.Capacity,timeUs){Timing=current.Timing}};
            }
            output[replacement.Slot]=member;
        }
        return output;
    }
    public static void Validate(WorldState world,ShipState ship,FighterServiceRecord record){
        var stock=Available(world,ship,record.StartSequence!.Value);
        if(record.Replacements is null||record.Replacements.Any(r=>r is null)||record.Replacements.Count>ship.Fighter!.Settings.Members.Count
            ||!record.Replacements.Select(r=>r.ReplacementMemberId).SequenceEqual(stock.Take(record.Replacements.Count))
            ||record.Replacements.Select(r=>r.Slot).Distinct().Count()!=record.Replacements.Count
            ||record.Replacements.Any(r=>r.Slot<0||r.Slot>=ship.Fighter.Settings.Members.Count)
            ||record.Replacements.Count!=Math.Min(ship.Fighter.Settings.Members.Count-record.Members.Count,stock.Count)
            ||(record.Status=="completed")!=(record.DeliveredMembers is not null))
            throw new EngineException("CHECKPOINT_FIGHTER_REPLACEMENT","Replacement reservation, completion or finite stock differs from history.");
    }
}
