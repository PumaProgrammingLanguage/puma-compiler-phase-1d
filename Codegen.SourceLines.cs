using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Puma
{
    internal partial class Codegen
    {
        private sealed class CppOutput(bool mapLines = false)
        {
            private static readonly Regex LineMarker = new(@"^([ \t]*)\x01([0-9]+)\x02", RegexOptions.Multiline);
            private readonly StringBuilder _text = new();
            private int? _sourceLine;

            public int Length => _text.Length;
            public CppOutput CreateBuffer() => new(mapLines);
            public override string ToString() => _text.ToString();
            public string GetUnmappedText() => LineMarker.Replace(ToString(), "$1");

            public CppOutput Append(string text) { _text.Append(text); return this; }
            public CppOutput Append(CppOutput output) => Append(output.ToString());
            public CppOutput AppendLine() { _text.AppendLine(); return this; }

            public CppOutput AppendLine(string text)
            {
                if (_sourceLine is { } line && text.Length != 0)
                {
                    _text.Append('\u0001').Append(line.ToString(CultureInfo.InvariantCulture)).Append('\u0002');
                }
                _text.AppendLine(text);
                return this;
            }

            public void AppendMappedLine(string text, SourceSpan? span)
            {
                using var mapping = Map(span);
                AppendLine(text);
            }

            public Mapping Map(SourceSpan? span)
            {
                if (!mapLines || span is not { StartLine: > 0 } location) return default;
                var previous = _sourceLine;
                _sourceLine = location.StartLine;
                return new Mapping(this, previous);
            }

            public readonly struct Mapping(CppOutput? output, int? previous) : IDisposable
            {
                public void Dispose()
                {
                    if (output != null) output._sourceLine = previous;
                }
            }

            public string Render(string? pumaPath, string generatedPath)
            {
                if (pumaPath == null) return ToString();

                var sourceFile = QuoteLinePath(pumaPath);
                var generatedFile = QuoteLinePath(generatedPath);
                using var reader = new StringReader(ToString());
                var result = new StringBuilder();
                var physicalLine = 1;
                var mapped = false;
                while (reader.ReadLine() is { } line)
                {
                    var marker = LineMarker.Match(line);
                    if (marker.Success)
                    {
                        result.Append($"#line {marker.Groups[2].Value}");
                        if (!mapped) result.Append(' ').Append(sourceFile);
                        result.AppendLine();
                        line = marker.Groups[1].Value + line[marker.Length..];
                        physicalLine++;
                        mapped = true;
                    }
                    else if (mapped)
                    {
                        result.AppendLine($"#line {(physicalLine + 1).ToString(CultureInfo.InvariantCulture)} {generatedFile}");
                        physicalLine++;
                        mapped = false;
                    }
                    result.AppendLine(line);
                    physicalLine++;
                }
                return result.ToString();
            }

            private static string QuoteLinePath(string path) => "\"" + path.Replace("\\", "/", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";
        }
    }
}
