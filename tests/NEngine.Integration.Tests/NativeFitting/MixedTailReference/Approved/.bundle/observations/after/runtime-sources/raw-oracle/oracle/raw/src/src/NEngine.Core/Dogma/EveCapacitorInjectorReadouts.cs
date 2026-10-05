namespace NEngine.Core.Dogma;

internal static class EveCapacitorInjectorReadouts
{
    public static void Add(EveFitAnalysis analysis,Dictionary<string,EveMetricReadout> rows)
    {
        static string Escape(string value)=>value.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal);
        foreach(var (instance,injector) in analysis.CapacitorInjectors.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var segment=Escape(instance);
            var prefix="capacitorInjectors/"+segment+"/";
            var pointer="/capacitorInjectors/"+segment+"/";
            var module="module."+instance+"/";
            var charge="charge."+instance+"/";
            var consumption=module+"56";
            var context=new List<string>{pointer+"active",pointer+"scope",pointer+"typeId",pointer+"chargeTypeId"};
            var stockIndex=analysis.Inventory?.Magazines.FindIndex(m=>m.ModuleId==instance)??-1;
            if(stockIndex>=0)context.Add("/inventory/magazines/"+stockIndex+"/loaded");
            void AddRow(string field,double value,string unit,string basis,params string[] inputKeys)
            {
                var dependencies=inputKeys.Append(consumption).ToArray();
                rows.Add(prefix+field,new(pointer+field,value,unit,"available",null,basis,
                    inputKeys.Where(k=>analysis.Attributes.ContainsKey(k)&&injector.Inputs.ContainsKey(k)).ToArray(),
                    dependencies,context.Concat(dependencies.Where(injector.Inputs.ContainsKey)
                        .Select(k=>pointer+"inputs/"+Escape(k))).ToArray(),
                    "fitted_one_charge_potential_not_paid_delivery_or_sustainable_supply",
                    ["FINITE_LOADED_STOCK_NOT_INCLUDED","CARGO_RESERVE_AND_RUNTIME_TRANSFER_NOT_INCLUDED"]));
            }
            AddRow("amountGj",injector.AmountGj,"gj","fitted_charge_capacitor_bonus_per_activation",charge+"67");
            AddRow("cycleSeconds",injector.CycleSeconds,"s","fitted_duration_milliseconds_divided_by_1000",module+"73");
            AddRow("magazineCharges",injector.MagazineCharges,"count","floor_fitted_module_capacity_over_charge_volume_not_loaded_stock",module+"38",charge+"161");
            AddRow("reloadSeconds",injector.ReloadSeconds,"s","fitted_reload_milliseconds_divided_by_1000",module+"1795");
        }
    }
}
