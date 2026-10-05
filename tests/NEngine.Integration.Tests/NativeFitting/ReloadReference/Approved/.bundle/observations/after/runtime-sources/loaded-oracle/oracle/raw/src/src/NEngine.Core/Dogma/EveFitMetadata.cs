namespace NEngine.Core.Dogma;

public static class EveFitMetadata
{
    public const int MaximumNotesLength=8192;
    public const int MaximumFolderIdLength=120;
    public static void Validate(EveFitRequest fit){
        if(fit.Notes is {} notes&&(notes.Length>MaximumNotesLength||notes.Contains('\0'))
            ||fit.FolderId is {} folder&&(string.IsNullOrWhiteSpace(folder)||folder.Length>MaximumFolderIdLength
                ||folder!=folder.Trim()||folder.Any(char.IsControl)))
            throw new EngineException("EVE_FIT_METADATA","Notes up to 8192 UTF-16 code units without NUL, and an optional bounded opaque folder ID without controls or surrounding whitespace, are required.");
    }
}
