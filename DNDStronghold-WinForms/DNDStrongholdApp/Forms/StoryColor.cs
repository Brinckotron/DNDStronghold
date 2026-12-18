using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DNDStrongholdApp.Forms
{
    public enum StoryMark
    {
        Tag,
        Condition,
        Value
    }

    public readonly record struct StorySpan(int Start, int Length, StoryMark Mark);

    /// <summary>Colors story markup. Prose stays as it is. Tags, conditions, and values are marked.</summary>
    public static class StoryColor
    {
        public static readonly Color Tag = Color.FromArgb(20, 90, 180);
        public static readonly Color Condition = Color.FromArgb(16, 120, 48);
        public static readonly Color Value = Color.FromArgb(70, 70, 70);

        private static bool _applying;
        private static Font? _bold;

        public static List<StorySpan> Mark(string? text)
        {
            var spans = new List<StorySpan>();
            if (string.IsNullOrEmpty(text)) return spans;
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == '{' && TryTag(text, i, out int tagEnd))
                {
                    Add(spans, i, tagEnd - i, StoryMark.Tag);
                    i = tagEnd;
                    continue;
                }
                if (text[i] == '[' && TryBracket(text, i, spans, out int bracketEnd))
                {
                    i = bracketEnd;
                    continue;
                }
                i++;
            }
            return spans;
        }

        public static void Apply(RichTextBox box)
        {
            if (_applying || box == null || !box.IsHandleCreated) return;
            _applying = true;
            int caret = box.SelectionStart;
            int length = box.SelectionLength;
            var scroll = new ScrollPoint();
            SendMessage(box.Handle, EmGetScrollPos, IntPtr.Zero, ref scroll);
            SendMessage(box.Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
            IntPtr mask = SendMessage(box.Handle, EmSetEventMask, IntPtr.Zero, IntPtr.Zero);
            try
            {
                string text = box.Text ?? string.Empty;
                var spans = Mark(text);
                box.SelectAll();
                box.SelectionColor = box.ForeColor;
                box.SelectionFont = box.Font;
                Font bold = Bold(box.Font);
                foreach (var span in spans)
                {
                    if (span.Start < 0 || span.Length <= 0 || span.Start + span.Length > text.Length) continue;
                    box.Select(span.Start, span.Length);
                    box.SelectionColor = span.Mark switch
                    {
                        StoryMark.Tag => Tag,
                        StoryMark.Condition => Condition,
                        _ => Value
                    };
                    if (span.Mark == StoryMark.Value)
                        box.SelectionFont = bold;
                }
                int max = box.TextLength;
                if (caret < 0) caret = 0;
                if (caret > max) caret = max;
                if (length < 0) length = 0;
                if (caret + length > max) length = max - caret;
                box.Select(caret, length);
                SendMessage(box.Handle, EmSetScrollPos, IntPtr.Zero, ref scroll);
            }
            finally
            {
                SendMessage(box.Handle, EmSetEventMask, IntPtr.Zero, mask);
                SendMessage(box.Handle, WmSetRedraw, (IntPtr)1, IntPtr.Zero);
                _applying = false;
                box.Invalidate();
            }
        }

        private static bool TryTag(string text, int start, out int end)
        {
            end = start;
            int close = text.IndexOf('}', start + 1);
            if (close < 0) return false;
            if (close == start + 1) return false;
            for (int i = start + 1; i < close; i++)
            {
                char c = text[i];
                if (!(char.IsLetterOrDigit(c) || c == '.' || c == '_')) return false;
            }
            end = close + 1;
            return true;
        }

        private static bool TryBracket(string text, int start, List<StorySpan> spans, out int end)
        {
            end = start;
            int i = start + 1;
            bool slash = false;
            if (i < text.Length && text[i] == '/')
            {
                slash = true;
                i++;
            }
            int word = i;
            if (i < text.Length && char.IsDigit(text[i]))
            {
                while (i < text.Length && char.IsDigit(text[i])) i++;
                if (i >= text.Length || text[i] != ']') return false;
                Add(spans, start, word - start, StoryMark.Condition);
                Add(spans, word, i - word, StoryMark.Value);
                Add(spans, i, 1, StoryMark.Condition);
                end = i + 1;
                return true;
            }
            while (i < text.Length && char.IsLetter(text[i])) i++;
            string name = text.Substring(word, i - word);
            if (slash)
            {
                if (!name.Equals("if", StringComparison.OrdinalIgnoreCase)) return false;
                if (i >= text.Length || text[i] != ']') return false;
                Add(spans, start, i - start + 1, StoryMark.Condition);
                end = i + 1;
                return true;
            }
            if (name.Equals("if", StringComparison.OrdinalIgnoreCase))
                return ColorHeader(text, start, i, spans, out end);
            if (!name.Equals("else", StringComparison.OrdinalIgnoreCase)) return false;
            int j = i;
            while (j < text.Length && char.IsWhiteSpace(text[j])) j++;
            if (StartsWord(text, j, "if"))
                return ColorHeader(text, start, j + 2, spans, out end);
            if (j >= text.Length || text[j] != ']') return false;
            Add(spans, start, j - start + 1, StoryMark.Condition);
            end = j + 1;
            return true;
        }

        private static bool ColorHeader(string text, int start, int content, List<StorySpan> spans, out int end)
        {
            end = start;
            var local = new List<StorySpan>();
            int greenFrom = start;
            int i = content;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '"' || c == '\'')
                {
                    int close = i + 1;
                    while (close < text.Length && text[close] != c) close++;
                    if (close < text.Length) close++;
                    Flush(local, ref greenFrom, i);
                    Add(local, i, close - i, StoryMark.Value);
                    greenFrom = close;
                    i = close;
                    continue;
                }
                if (c == '{')
                {
                    if (!TryTag(text, i, out int tagEnd))
                    {
                        i++;
                        continue;
                    }
                    Flush(local, ref greenFrom, i);
                    Add(local, i, tagEnd - i, StoryMark.Tag);
                    greenFrom = tagEnd;
                    i = tagEnd;
                    continue;
                }
                if ((c == '-' && i + 1 < text.Length && char.IsDigit(text[i + 1])) || char.IsDigit(c))
                {
                    int j = c == '-' ? i + 1 : i;
                    while (j < text.Length && char.IsDigit(text[j])) j++;
                    Flush(local, ref greenFrom, i);
                    Add(local, i, j - i, StoryMark.Value);
                    greenFrom = j;
                    i = j;
                    continue;
                }
                if (c == ']')
                {
                    Flush(local, ref greenFrom, i);
                    Add(local, i, 1, StoryMark.Condition);
                    spans.AddRange(local);
                    end = i + 1;
                    return true;
                }
                i++;
            }
            return false;
        }

        private static void Flush(List<StorySpan> spans, ref int from, int to)
        {
            if (to > from) Add(spans, from, to - from, StoryMark.Condition);
            from = to;
        }

        private static bool StartsWord(string text, int at, string word)
        {
            if (at < 0 || at + word.Length > text.Length) return false;
            if (!text.AsSpan(at, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase)) return false;
            return at + word.Length == text.Length || !char.IsLetter(text[at + word.Length]);
        }

        private static void Add(List<StorySpan> spans, int start, int length, StoryMark mark)
        {
            if (length <= 0) return;
            if (spans.Count > 0)
            {
                var last = spans[^1];
                if (last.Mark == mark && last.Start + last.Length == start)
                {
                    spans[^1] = new StorySpan(last.Start, last.Length + length, mark);
                    return;
                }
            }
            spans.Add(new StorySpan(start, length, mark));
        }

        private static Font Bold(Font basis)
        {
            if (_bold == null || _bold.FontFamily != basis.FontFamily || Math.Abs(_bold.Size - basis.Size) > 0.1f)
            {
                var previous = _bold;
                _bold = new Font(basis, FontStyle.Bold);
                previous?.Dispose();
            }
            return _bold;
        }

        private const int WmSetRedraw = 0x000B;
        private const int EmSetEventMask = 0x0431;
        private const int EmGetScrollPos = 0x04DD;
        private const int EmSetScrollPos = 0x04DE;

        [StructLayout(LayoutKind.Sequential)]
        private struct ScrollPoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref ScrollPoint lParam);
    }
}
