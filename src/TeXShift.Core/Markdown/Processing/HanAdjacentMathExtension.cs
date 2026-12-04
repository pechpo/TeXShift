using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Mathematics;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;

namespace TeXShift.Core.Markdown.Processing
{
    internal sealed class HanAdjacentMathExtension : IMarkdownExtension
    {
        public void Setup(MarkdownPipelineBuilder pipeline) =>
            pipeline.InlineParsers.Replace<MathInlineParser>(new HanAdjacentMathParser());

        public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }

        private sealed class HanAdjacentMathParser : MathInlineParser
        {
            private static readonly Regex DelimiterOrLineEnd = new Regex(
                @"(?<!\\)\$+|[\r\n\x00]", RegexOptions.Compiled);

            public override bool Match(InlineProcessor processor, ref StringSlice slice)
            {
                var candidate = slice;
                if (!base.Match(processor, ref candidate))
                {
                    bool followsHan = IsHan(slice.PeekCharExtra(-1));
                    int delimiterLength = slice.PeekChar() == '$' ? 2 : 1;
                    int contentStart = slice.Start + delimiterLength;
                    var closing = DelimiterOrLineEnd.Match(slice.Text, contentStart, slice.End + 1 - contentStart);
                    while (closing.Success && closing.Value[0] == '$' && closing.Length < delimiterLength)
                        closing = closing.NextMatch();
                    if (!closing.Success || closing.Value[0] != '$') return false;

                    int afterClosing = closing.Index + closing.Length;
                    bool precedesHan = afterClosing <= slice.End && IsHan(slice.Text[afterClosing]);
                    if (!followsHan && !precedesHan) return false;

                    // Treat adjacent Han characters as delimiter boundaries for Markdig.
                    // Keep the original offsets and restore the source slice after parsing.
                    string boundaryText = slice.Text;
                    if (followsHan)
                    {
                        var text = new StringBuilder(boundaryText);
                        text[slice.Start - 1] = '.';
                        boundaryText = text.ToString();
                    }
                    int boundaryEnd = precedesHan ? afterClosing - 1 : slice.End;
                    candidate = new StringSlice(boundaryText, slice.Start, boundaryEnd, slice.NewLine);
                    if (!base.Match(processor, ref candidate)) return false;

                    var math = (MathInline)processor.Inline;
                    math.Content = new StringSlice(slice.Text, math.Content.Start, math.Content.End, math.Content.NewLine);
                }

                slice.Start = candidate.Start;
                return true;
            }

            private static bool IsHan(char value) =>
                (value >= '\u3400' && value <= '\u4DBF') || (value >= '\u4E00' && value <= '\u9FFF')
                || (value >= '\uF900' && value <= '\uFAFF');
        }
    }
}
