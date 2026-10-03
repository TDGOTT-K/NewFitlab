using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Host.Static.Files;

internal sealed class FileInputException(EveNativeStaticFileResult result) : Exception
{
    internal EveNativeStaticFileResult Result { get; } = result;
}

internal static class FileErrors
{
    internal static EveNativeStaticFileResult Create(int code, string stage, string category,
        string? path = null, long? line = null, long? bytePosition = null, string? field = null,
        int? id = null, string? detail = null, EveStaticRecordSource? otherSource = null)
        => new(code, JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "native-static-file-error-v1", stage,
            error = new
            {
                category, path, line, bytePosition, field, id, detail,
                otherSource = otherSource is null ? null : new
                {
                    file = new
                    {
                        path = otherSource.File.Path, bytes = otherSource.File.Bytes,
                        sha256 = otherSource.File.Sha256, gitBlob = otherSource.File.GitBlob
                    },
                    line = otherSource.Line, rawLine = otherSource.RawLine, raw = otherSource.Raw
                }
            }
        }));

    internal static EveNativeStaticFileResult Data(EveStaticDataError error)
        => Create(4, "Data", error.Category.ToString(), error.Path, error.Line, field: error.Field,
            id: error.Id, detail: error.Detail, otherSource: error.OtherSource);

    internal static FileInputException Schema(string path, string field, string detail,
        string category = "Schema") => new(Create(2, "Protocol", category, path, field: field, detail: detail));
}
