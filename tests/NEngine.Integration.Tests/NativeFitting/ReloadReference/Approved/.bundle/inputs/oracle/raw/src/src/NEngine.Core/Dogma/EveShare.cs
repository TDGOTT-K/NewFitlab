using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveShareDocument
{
    public required int SchemaVersion { get; init; }
    public required string Kind { get; init; }
    public EveFitDocument? Fit { get; init; }
    public EveStudyDocument? Study { get; init; }
}
public sealed record EveShareEncoded(string Code,string Kind,string FitHash,string ContentSha256,int DocumentBytes)
{
    public string RuleVersion=>EveShare.RuleVersion;
    public string Scope=>EveShare.Scope;
}
public sealed record EveShareDecoded(EveShareDocument Document,string FitHash,string ContentSha256)
{
    public string RuleVersion=>EveShare.RuleVersion;
    public string Scope=>EveShare.Scope;
}

/// <summary>Lossless, bounded native document transport; validation belongs to existing document authorities.</summary>
public static class EveShare
{
    public const string RuleVersion="native-share-brotli-v1";
    public const string Scope="complete_native_document_readonly_checksum_not_authentication_no_ui_code_migration";
    public const int MaximumDocumentBytes=4*1024*1024;
    public static int MaximumCodeCharacters=>100+4*((BrotliEncoder.GetMaxCompressedLength(MaximumDocumentBytes)+2)/3);
    private static readonly JsonSerializerOptions Compact=new(Wire.Json){WriteIndented=false};
    private static readonly UTF8Encoding Utf8=new(false,true);
    private static string Validate(SdeStore store,EveShareDocument document){
        if(document is null||document.SchemaVersion!=1)throw new EngineException("SHARE_DOCUMENT","A supported native share document is required.");
        if(document.Kind=="fit"&&document.Fit is {} fit&&document.Study is null){
            if(fit.Fit is null||fit.Source is null)throw new EngineException("SHARE_DOCUMENT","Complete native fit document required.");
            _=new EveEditor(store).Import(fit);return fit.FitHash;
        }
        if(document.Kind=="study"&&document.Study is {} study&&document.Fit is null){
            _=EveStaticStudy.Replay(store,study);return Wire.Hash(study.Request.Fit);
        }
        throw new EngineException("SHARE_DOCUMENT","Kind must select exactly one fit or study document.");
    }
    public static EveShareEncoded Encode(SdeStore store,EveShareDocument document){
        if(document is null)throw new EngineException("SHARE_DOCUMENT","Native document required.");
        byte[] bytes;
        try{bytes=JsonSerializer.SerializeToUtf8Bytes(document,Compact);}
        catch(JsonException){throw new EngineException("SHARE_DOCUMENT","Document cannot be serialized under the strict native schema.");}
        if(bytes.Length>MaximumDocumentBytes)throw new EngineException("SHARE_LIMIT","Native share documents are limited to 4 MiB; no fields are truncated.");
        var snapshot=Wire.Parse<EveShareDocument>(Utf8.GetString(bytes));
        var fitHash=Validate(store,snapshot);
        var compressed=new byte[BrotliEncoder.GetMaxCompressedLength(bytes.Length)];
        if(!BrotliEncoder.TryCompress(bytes,compressed,out var written,quality:5,window:22))throw new EngineException("SHARE_ENCODING","Compression failed.");
        var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));
        var code="NFS1."+bytes.Length.ToString(CultureInfo.InvariantCulture)+"."+digest+"."+Base64(compressed.AsSpan(0,written));
        return new(code,snapshot.Kind,fitHash,digest,bytes.Length);
    }
    private static string Base64(ReadOnlySpan<byte> bytes)=>Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    public static EveShareDecoded Decode(SdeStore store,string code){
        if(code is null||code.Length>MaximumCodeCharacters+2)throw new EngineException("SHARE_LIMIT","Share code exceeds the bounded input budget.");
        code=code.Trim();
        var fields=code.Split('.',5,StringSplitOptions.None);
        if(fields.Length!=4||fields[0]!="NFS1")throw new EngineException("SHARE_FORMAT","Expected one NFS1 native share code; other UI formats are not migrated.");
        if(!int.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out var length)||length<1||length>MaximumDocumentBytes)
            throw new EngineException("SHARE_LIMIT","Declared document length must be 1..4194304 bytes.");
        if(fields[1]!=length.ToString(CultureInfo.InvariantCulture)||fields[2].Length!=64||fields[2].Any(c=>!(c is >= '0' and <= '9' or >= 'a' and <= 'f')))
            throw new EngineException("SHARE_FORMAT","Noncanonical length or checksum.");
        var body=fields[3];
        if(body.Length==0||body.Length%4==1||body.Any(c=>!(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_')))
            throw new EngineException("SHARE_FORMAT","Expected canonical unpadded base64url.");
        byte[] compressed;
        try{compressed=Convert.FromBase64String(body.Replace('-','+').Replace('_','/')+new string('=',(4-body.Length%4)%4));}
        catch(FormatException){throw new EngineException("SHARE_FORMAT","Malformed base64url.");}
        if(Base64(compressed)!=body)throw new EngineException("SHARE_FORMAT","Noncanonical base64url trailing bits.");
        if(compressed.Length>BrotliEncoder.GetMaxCompressedLength(MaximumDocumentBytes))throw new EngineException("SHARE_LIMIT","Compressed payload exceeds the input budget.");
        var bytes=new byte[length];
        using(var decoder=new BrotliDecoder()){
            var status=decoder.Decompress(compressed,bytes,out var consumed,out var written);
            if(status!=OperationStatus.Done||consumed!=compressed.Length||written!=length)
                throw new EngineException("SHARE_ENCODING","Truncated, trailing, invalid or over-expanding compressed payload.");
        }
        var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));
        if(digest!=fields[2])throw new EngineException("SHARE_INTEGRITY","Native share checksum mismatch.");
        EveShareDocument document;
        try{document=Wire.Parse<EveShareDocument>(Utf8.GetString(bytes));}
        catch(Exception e)when(e is JsonException or DecoderFallbackException||e is EngineException {Code:"EMPTY_DOCUMENT"}){throw new EngineException("SHARE_DOCUMENT","Strict UTF-8 JSON native document required; unknown and duplicate fields are rejected.");}
        var fitHash=Validate(store,document);
        return new(document,fitHash,digest);
    }
}
