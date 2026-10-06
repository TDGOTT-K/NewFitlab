namespace NEngine.Core;

public sealed record PhysicalMotionDefinition(string MassRef,string InertiaModifierRef);
public sealed record PhysicalMotionParameters(double MassKilograms,double InertiaModifier)
{
    public double ResponseSeconds=>Dogma.EveMotion.ResponseTime(MassKilograms,InertiaModifier);
}
public sealed record MotionAnchor(long TimeUs,Vec3 Position,Vec3 Velocity,Vec3 DesiredVelocity,
    string RuleVersion=MotionSystem.RuleVersion,double? ResponseSeconds=null);
public sealed record MotionSample(Vec3 Position,Vec3 Velocity);

public static class MotionSystem
{
    public const string RuleVersion="anchored-exponential-velocity-v3";
    public static void ValidateTime(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<=0||seconds>3600)
            throw new EngineException("MOTION_PARAMETERS","Explicit response time must be finite, positive and at most 3600 seconds.");
    }
    public static MotionSample Sample(MotionAnchor anchor,double responseSeconds,long now)
    {
        ValidateTime(responseSeconds);
        if(now<anchor.TimeUs)throw new EngineException("MOTION_CLOCK","Cannot sample before anchor.");
        var t=(now-anchor.TimeUs)/1e6;var x=t/responseSeconds;
        var fraction=x<.001?x*(1+x*(-.5+x*(1d/6+x*(-1d/24+x/120)))):1-Math.Exp(-x);
        var integrated=x<.001?t*x*(.5+x*(-1d/6+x*(1d/24+x*(-1d/120+x/720)))):t-responseSeconds*fraction;
        var delta=anchor.DesiredVelocity-anchor.Velocity;
        return new(anchor.Position+anchor.Velocity*t+delta*integrated,anchor.Velocity+delta*fraction);
    }
    public static void Reconcile(ShipState ship,long now)
    {
        if(!DroneSystem.InSpace(ship)){ship.Velocity=Vec3.Zero;return;}
        var requested=ship.CommandedVelocity??ship.Velocity;var speed=requested.Length();
        var desired=speed>ship.Capabilities!.MaxSpeed&&speed>0?requested*(ship.Capabilities.MaxSpeed/speed):requested;
        if(ship.InertiaSeconds is null){ship.Velocity=desired;ShipMicroJumpRuntime.UpdateFacing(ship);return;}
        var response=ship.Capabilities.InertiaSeconds??ship.InertiaSeconds.Value;
        if(ship.Motion is {} current&&current.DesiredVelocity==desired&&current.ResponseSeconds==response)return;
        if(ship.Motion is {} prior){
            var sample=Sample(prior,prior.ResponseSeconds??ship.InertiaSeconds.Value,now);
            ship.Position=sample.Position;ship.Velocity=sample.Velocity;ShipMicroJumpRuntime.UpdateFacing(ship);
        }
        ship.Motion=new(now,ship.Position,ship.Velocity,desired,ResponseSeconds:response);
    }
    public static void Advance(ShipState ship,long now,double dt)
    {
        if(ship.InertiaSeconds is not double seconds){ship.Position+=ship.Velocity*dt;ShipMicroJumpRuntime.UpdateFacing(ship);return;}
        var anchor=ship.Motion??throw new EngineException("MOTION_ANCHOR","Missing inertial motion anchor.");
        var sample=Sample(anchor,anchor.ResponseSeconds??seconds,now);
        ship.Position=sample.Position;ship.Velocity=sample.Velocity;ShipMicroJumpRuntime.UpdateFacing(ship);
    }
    public static void Stop(ShipState ship,long now)
    {
        ship.Velocity=Vec3.Zero;
        if(ship.InertiaSeconds is not null)ship.Motion=new(now,ship.Position,Vec3.Zero,Vec3.Zero,ResponseSeconds:ship.Capabilities?.InertiaSeconds??ship.InertiaSeconds);
    }
    public static void Validate(ShipState ship,ShipState original,long now)
    {
        if(ship.PhysicalMotion!=original.PhysicalMotion||ship.InertiaSeconds!=original.InertiaSeconds||(ship.InertiaSeconds is null)!=(ship.Motion is null))
            throw new EngineException("CHECKPOINT_MOTION","Motion definition or anchor missing.");
        if(ship.InertiaSeconds is not double seconds)return;
        var a=ship.Motion!;
        WorldFactory.CheckVector(a.Position);WorldFactory.CheckVector(a.Velocity);WorldFactory.CheckVector(a.DesiredVelocity);
        if(a.RuleVersion!=RuleVersion||a.TimeUs<0||a.TimeUs>now||a.ResponseSeconds is null)throw new EngineException("CHECKPOINT_MOTION","Invalid motion anchor.");
        var sample=Sample(a,a.ResponseSeconds.Value,now);
        if(sample.Position!=ship.Position||sample.Velocity!=ship.Velocity)
            throw new EngineException("CHECKPOINT_MOTION","Current position and velocity do not match analytic anchor.");
        if(ship.Destroyed){if(a.Velocity!=Vec3.Zero||a.DesiredVelocity!=Vec3.Zero)throw new EngineException("CHECKPOINT_MOTION","Destroyed ship must be frozen.");return;}
        var copy=Wire.Clone(ship);Reconcile(copy,now);
        if(copy.Motion!=a)throw new EngineException("CHECKPOINT_MOTION","Desired velocity differs from current command and capabilities.");
    }
}
