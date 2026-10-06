using NEngine.Core.Data;
using NEngine.Core.Fitting;
using System.Text.Json.Serialization;

namespace NEngine.Core.Dogma;

public sealed record EveOutputCurveQuery(OutputSelection Selection,OutputTarget? Target=null,
    string ReferencePolicy="weapon-size-ideal-v1",int Intervals=32,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] EveMetricContext? Context=null);
public sealed record EveOutputCurveReference(string ContributionId,int TypeId,double? WeaponSize,
    double? SignatureMeters,SdeValue? Source);
public sealed record EveOutputCurvePoint(double X,OutputTarget Target,OutputAggregate? Selection,OutputComparison? Comparison);
public sealed record EveOutputCurveSeries(string Axis,string Unit,double Minimum,double Maximum,
    double CurrentX,List<EveOutputCurvePoint> Points)
{
    public double? SampledPeak=>Points.Where(p=>p.Selection is{CompleteSelection:true,Total:not null}).Select(p=>p.Selection!.Total).Max();
}
public sealed record EveOutputCurveResult(EveDataBinding Source,string FitHash,EveOutputCurveQuery Query,string State,string? Reason,
    bool Ideal,OutputTarget? ReferenceTarget,List<EveOutputCurveReference> References,OutputAggregate? Baseline,
    OutputAggregate? Current,OutputComparison? CurrentComparison,List<EveOutputCurveSeries> Series,double? SampledPeak,
    List<FitIssue> Errors,List<FitIssue> Warnings)
{
    public string RuleVersion=>"static-output-curves-v1";
    public string PeakConvention=>"maximum_of_available_complete_sample_totals_not_analytic_peak";
    public string Scope=>"fixed_fit_selected_outputs_missile_delivery_assumed_not_combat_or_sustained_output";
    public double AngularLinearSpeedReferenceMeters=>10000;
}

// Query planning only: fitting, application, aggregation and comparisons use their existing authorities.
public sealed class EveOutputCurves(SdeStore store)
{
    public EveOutputCurveResult Analyze(EveFitRequest fit,EveOutputCurveQuery query){
        if(query is null||query.Selection is null||query.Intervals is <2 or >128||query.ReferencePolicy!="weapon-size-ideal-v1"
            ||query.Selection.Metric is not("nominalCycleDps" or "loadedCycleDps" or "appliedCycleDps" or "appliedLoadedCycleDps" or "effectiveCycleDps" or "effectiveLoadedCycleDps"))
            throw new EngineException("OUTPUT_CURVE_QUERY","Declared DPS selection, weapon-size-ideal-v1 policy and 2..128 intervals required.");
        var context=query.Context?.Normalize()??new EveMetricContext();
        if(context.Output?.Selection is not null || context.Output?.Target is not null || context.Output?.Targets.Count>0)
            throw new EngineException("OUTPUT_CURVE_CONTEXT","Curve context may declare reference policies only; selection and targets belong to the curve query.");
        new OutputQuery{Selection=query.Selection,Target=query.Target}.Validate();
        var calculator=new EveFitting(store,compactAnalysis:true);var ids=query.Selection.ContributionIds;
        var basis=OutputComparisons.BaselineMetric(query.Selection.Metric)??query.Selection.Metric;
        var policies=context.Output;
        var a=calculator.Analyze(fit,context with{Output=new(){CrystalReferencePolicy=policies?.CrystalReferencePolicy,FighterBombReferencePolicy=policies?.FighterBombReferencePolicy,Selection=new(basis,ids)}});
        var output=a.OutputContributions!;var baseline=output.Selection;
        var references=new List<EveOutputCurveReference>();var ideal=query.Target is null;var target=query.Target;
        EveOutputCurveResult Missing(string reason)=>new(output.Source,a.FitHash,query,"unavailable",reason,ideal,target,references,baseline,null,null,[],null,a.Errors,a.Warnings);
        if(baseline is not{CompleteSelection:true,Total:not null})return Missing("INCOMPLETE_OUTPUT_SELECTION");
        if(query.Selection.Metric.StartsWith("effective",StringComparison.Ordinal)&&target?.Layer is null)return Missing("TARGET_LAYER_REQUIRED");
        var items=output.Items.Where(i=>ids.Contains(i.Id,StringComparer.Ordinal)).ToList();
        if(items.Count==0)return Missing("INCOMPLETE_OUTPUT_SELECTION");
        var radii=new List<double>();var ranges=new List<double>();
        foreach(var item in items){
            var app=item.Application;
            if(ideal){
                var has=store.ExplicitAttributes(item.Source.TypeId).ContainsKey(128);
                var source=has?store.Attribute(item.Source.TypeId,128):null;var size=source?.Value;
                double? radius=size switch{1=>40,2=>125,3=>400,4=>3000,_=>null};
                references.Add(new(item.Id,item.Source.TypeId,size,radius,source));
                if(radius is null)return Missing("WEAPON_SIZE_REFERENCE_UNAVAILABLE");
            }
            var missile=app.MissileParameters??app.FighterParameters?.Application;
            if(missile is not null)radii.Add(missile.ExplosionRadiusMeters);
            var range=app.TurretParameters is {} turret?turret.OptimalMeters+3*turret.Settings.FalloffMeters:
                (app.RangeMeters??app.MissileFlight?.NominalPathMeters??0)+3*(app.FighterParameters?.FalloffMeters??0);
            ranges.Add(range);
        }
        if(ideal)target=new("weapon-size-ideal-reference",0,references.Select(r=>r.SignatureMeters!.Value).Concat(radii).Max(),0,0);
        if(target!.DistanceMeters is not double distance||target.SignatureMeters is not double signature||target.SpeedMetersPerSecond is null||target.AngularRadiansPerSecond is not double angle)
            return Missing("TARGET_GEOMETRY_REQUIRED");
        if(distance>1e7||signature>1e7||angle>100)return Missing("TARGET_OUTSIDE_CURVE_POLICY_RANGE");
        var angular=items.Where(i=>i.Application.TurretParameters?.Settings.SignatureResolutionMeters>0)
            .Select(i=>i.Application.TurretParameters!.Settings.Tracking*signature/i.Application.TurretParameters.Settings.SignatureResolutionMeters).ToList();
        var axes=new[]{("distance","m",0d,Math.Min(1e7,new[]{1000d,distance*1.5}.Concat(ranges.Select(r=>r*1.15)).Max()),distance),
            ("signature","m",Math.Min(.1,signature),Math.Min(1e7,new[]{400d,signature*2}.Concat(radii.Select(r=>r*2)).Max()),signature),
            ("angular","rad/s",0d,Math.Min(100,new[]{.02,angle*2}.Concat(angular.Select(r=>r*3)).Max()),angle)};
        var metric=query.Selection.Metric is "nominalCycleDps"?"appliedCycleDps":query.Selection.Metric is "loadedCycleDps"?"appliedLoadedCycleDps":query.Selection.Metric;
        var current=calculator.Analyze(fit,context with{Output=new(){CrystalReferencePolicy=policies?.CrystalReferencePolicy,FighterBombReferencePolicy=policies?.FighterBombReferencePolicy,Selection=new(metric,ids),Target=target}}).OutputContributions!;
        if(current.Selection is not{CompleteSelection:true,Total:not null})return Missing("CURRENT_APPLICATION_UNAVAILABLE") with{Current=current.Selection,CurrentComparison=current.Comparison};
        var series=new List<EveOutputCurveSeries>();var planned=new List<(EveOutputCurveSeries Series,double X,OutputTarget Target)>();
        foreach(var (axis,unit,low,high,x) in axes){
            var xs=new SortedSet<double>(Enumerable.Range(0,query.Intervals+1).Select(i=>low+(high-low)*i/query.Intervals));
            xs.Add(x);
            if(axis=="signature")foreach(var r in radii.Where(r=>r>=low&&r<=high))xs.Add(r);
            if(axis=="distance")foreach(var item in items){
                var edge=item.Application.TurretParameters?.OptimalMeters??item.Application.RangeMeters??item.Application.MissileFlight?.NominalPathMeters;
                if(edge is double b&&b>=low&&b<=high){xs.Add(b);if(Math.BitIncrement(b)<=high)xs.Add(Math.BitIncrement(b));}
            }
            var curve=new EveOutputCurveSeries(axis,unit,low,high,x,[]);series.Add(curve);
            foreach(var value in xs){
                var sample=target with{Id="curve-"+planned.Count};
                sample=axis switch{"distance"=>sample with{DistanceMeters=value},"signature"=>sample with{SignatureMeters=value},_=>sample with{AngularRadiansPerSecond=value}};
                planned.Add((curve,value,sample));
            }
        }
        if(planned.Count>4096)return Missing("CURVE_SAMPLE_LIMIT");
        var batchSize=Math.Min(256,16384/Math.Max(1,output.Items.Count)-1);
        if(batchSize<1)return Missing("CURVE_CONTRIBUTION_LIMIT");
        foreach(var batch in planned.Chunk(batchSize)){
            var analysis=calculator.Analyze(fit,context with{Output=new(){CrystalReferencePolicy=policies?.CrystalReferencePolicy,FighterBombReferencePolicy=policies?.FighterBombReferencePolicy,Selection=new(metric,ids),Targets=batch.Select(p=>p.Target).ToList()}}).OutputContributions!;
            var samples=analysis.Samples.ToDictionary(s=>s.Target.Id);
            foreach(var p in batch){var sample=samples[p.Target.Id];p.Series.Points.Add(new(p.X,sample.Target,sample.Selection,sample.Comparison));}
        }
        var values=series.SelectMany(s=>s.Points).Where(p=>p.Selection is{CompleteSelection:true,Total:not null}).Select(p=>p.Selection!.Total!.Value).ToList();
        return new(output.Source,a.FitHash,query,"ready",null,ideal,target,references,baseline,current.Selection,current.Comparison,series,
            values.Count==0?null:values.Max(),a.Errors,a.Warnings);
    }
}
