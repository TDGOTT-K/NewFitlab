namespace NEngine.Core.Dogma;

/// <summary>Exact typed trace equality: signed zeros are equal; no rounding or tolerance.</summary>
public static class DogmaTraceComparison
{
    public static bool Exact(DogmaTrace expected,DogmaTrace supplied)=>
        supplied is not null&&supplied.Dependencies is not null&&supplied.Steps is not null&&
        (expected with{Dependencies=supplied.Dependencies,Steps=supplied.Steps})==supplied&&
        expected.Dependencies.SequenceEqual(supplied.Dependencies)&&
        expected.Steps.Count==supplied.Steps.Count&&expected.Steps.Zip(supplied.Steps).All(p=>Step(p.First,p.Second));
    static bool Step(DogmaStep expected,DogmaStep supplied)=>supplied is not null&&
        (expected with{Formula=supplied.Formula})==supplied&&Formula(expected.Formula,supplied.Formula);
    static bool Formula(DogmaFormula? expected,DogmaFormula? supplied)=>expected is null?supplied is null:
        supplied is not null&&supplied.Arguments is not null&&
        (expected with{Arguments=supplied.Arguments})==supplied&&expected.Arguments.Count==supplied.Arguments.Count&&
        expected.Arguments.Zip(supplied.Arguments).All(p=>Formula(p.First,p.Second));
}
