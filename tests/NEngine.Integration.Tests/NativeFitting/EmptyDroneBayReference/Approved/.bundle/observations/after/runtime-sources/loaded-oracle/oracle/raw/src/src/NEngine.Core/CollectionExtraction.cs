namespace NEngine.Core;

public sealed record CollectionExtractionResult(long CollectedUnits,long WastedUnits);

/// <summary>Shared finite resource arithmetic; caller commits both inventories atomically.</summary>
public static class CollectionExtraction
{
    public static CollectionExtractionResult Calculate(long remaining,decimal unitVolume,decimal freeVolume,decimal yieldVolume,decimal wasteMultiplier,double wasteProbability,double roll){
        if(remaining is <0 or >CollectionSites.MaximumUnits||unitVolume<=0||freeVolume<0||yieldVolume<0||wasteMultiplier<0||!double.IsFinite(wasteProbability)||wasteProbability is <0 or >1||!double.IsFinite(roll)||roll is <0 or >=1)
            throw new EngineException("COLLECTION_EXTRACTION_INPUT","Finite nonnegative inventory, volumes and bounded probability required.");
        var quantity=(long)Math.Min(remaining,decimal.Floor(Math.Min(yieldVolume,freeVolume)/unitVolume));
        var waste=roll<wasteProbability?(long)Math.Min(remaining-quantity,decimal.Floor(quantity*wasteMultiplier)):0;
        return new(quantity,waste);
    }
}
