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

            public string Render(string? pumaPath)
            {
                if (pumaPath == null) return ToString();

                var sourceFile = QuoteLinePath(Path.GetFileName(pumaPath));
                using var reader = new StringReader(ToString());
                var result = new StringBuilder();
                var wroteSourceFile = false;
                while (reader.ReadLine() is { } line)
                {
                    var marker = LineMarker.Match(line);
                    if (marker.Success)
                    {
                        result.Append($"#line {marker.Groups[2].Value}");
                        if (!wroteSourceFile)
                        {
                            result.Append(' ').Append(sourceFile);
                            wroteSourceFile = true;
                        }
                        result.AppendLine();
                        line = marker.Groups[1].Value + line[marker.Length..];
                    }
                    result.AppendLine(line);
                }
                return result.ToString();
            }

            private static string QuoteLinePath(string path) => "\"" + path.Replace("\\", "/", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";
        }
    }
}
