using System.Runtime.CompilerServices;
using NEngine.Core.Data;
namespace NEngine.Core.Dogma;
// Validated immutable SDE templates; every graph receives owned mutable dictionaries.
internal sealed class EveSourceTemplates
{
 static readonly ConditionalWeakTable<SdeStore,EveSourceTemplates> Sources=new();
 readonly object gate=new();readonly Dictionary<int,DogmaItem> items=[];
 Dictionary<int,DogmaAttribute>? definitions;
 internal static EveSourceTemplates For(SdeStore store)=>Sources.GetValue(store,_=>new());
 internal Dictionary<int,DogmaAttribute> Definitions(Func<Dictionary<int,DogmaAttribute>> build){lock(gate){definitions??=build();return new(definitions);}}
 internal DogmaItem Item(int type,Func<DogmaItem> build){lock(gate){
  if(!items.TryGetValue(type,out var template)){template=build();if(items.Count>=2048)items.Clear();items[type]=template;}
  return template with{Attributes=new(template.Attributes),RequiredSkills=new(template.RequiredSkills)};
 }}
}
