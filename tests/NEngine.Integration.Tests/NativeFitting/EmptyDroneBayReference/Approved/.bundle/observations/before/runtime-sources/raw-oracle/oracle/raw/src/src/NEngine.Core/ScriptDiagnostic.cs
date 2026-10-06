using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptDiagnosticPhase>))]
public enum ScriptDiagnosticPhase { sourceValidation, parse, strategyAndSerialization, outputValidation, controllerValidation }
[JsonConverter(typeof(JsonStringEnumConverter<ScriptLocationState>))]
public enum ScriptLocationState { known, unavailable }

/// <summary>Coordinates refer only to submitted source: one-based line, zero-based UTF-16 column.</summary>
public sealed record ScriptSourceLocation(ScriptLocationState State,int? Line,int? Column,string? ReasonCode);
public sealed record ScriptDiagnostic(string Code,ScriptDiagnosticPhase Phase,string Message,bool MessageTruncated,
    string? ExceptionType,string? SourceHash,ScriptSourceLocation Location)
{
    public const int MessageLimit=512;
    public static ScriptDiagnostic Create(string code,ScriptDiagnosticPhase phase,string message,string? exceptionType=null,
        string? sourceHash=null,ScriptSourceLocation? location=null)
    {
        var length=Math.Min(message.Length,MessageLimit);
        if(length<message.Length&&length>0&&char.IsHighSurrogate(message[length-1]))length--;
        return new(code,phase,message[..length],length<message.Length,exceptionType,sourceHash,
            location??new(ScriptLocationState.unavailable,null,null,"NO_SOURCE_LOCATION"));
    }
}
