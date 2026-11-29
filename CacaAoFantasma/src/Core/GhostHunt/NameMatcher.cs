using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CacaAoFantasma.Core.GhostHunt
{
    /// <summary>Um nome de jogador conhecido pelo host (id + nome exibido).</summary>
    public readonly struct NamedPlayer
    {
        public readonly byte PlayerId;
        public readonly string Name;
        public NamedPlayer(byte playerId, string name) { PlayerId = playerId; Name = name ?? ""; }
    }

    /// <summary>Trecho do texto ORIGINAL que cita um jogador: [Start, End).</summary>
    public readonly struct NameMention
    {
        public readonly byte PlayerId;
        public readonly int Start;
        public readonly int End;
        public NameMention(byte playerId, int start, int end) { PlayerId = playerId; Start = start; End = end; }
    }

    /// <summary>
    /// Encontra nomes de jogadores numa mensagem ignorando maiúsculas/minúsculas, acentos e pontuação.
    /// O texto é dividido em "palavras" (sequências de letras/dígitos). Um nome é citado quando uma ou mais
    /// palavras CONSECUTIVAS, coladas, formam exatamente o nome compactado. Assim:
    ///   "Fulano", "FULANO!", "f.u.l.a.n.o", "ful-ano", "Fúlano"  → citam "Fulano";
    ///   "banana" NÃO cita "Ana" (o nome precisa começar e terminar em limite de palavra).
    /// Lógica pura: sem dependência do Unity/Among Us.
    /// </summary>
    public static class NameMatcher
    {
        private readonly struct Token
        {
            public readonly string Text; public readonly int Start; public readonly int End;
            public Token(string text, int start, int end) { Text = text; Start = start; End = end; }
        }

        /// <summary>Minúscula e sem acento; null se não for letra/dígito.</summary>
        public static string Fold(char c)
        {
            if (!char.IsLetterOrDigit(c)) return null;
            string decomposed = char.ToString(c).Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char d in decomposed)
                if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(d));
            return sb.ToString();
        }

        /// <summary>Nome só com letras/dígitos, minúsculo e sem acento ("Zap.Zyn!" → "zapzyn").</summary>
        public static string Compact(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in StripRichText(s)) { var f = Fold(c); if (f != null) sb.Append(f); }
            return sb.ToString();
        }

        /// <summary>Remove marcações &lt;...&gt; (rich text do TextMeshPro) que alguns mods colocam no nome.</summary>
        public static string StripRichText(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('<') < 0) return s ?? "";
            var sb = new StringBuilder(s.Length);
            bool inTag = false;
            foreach (char c in s)
            {
                if (c == '<') { inTag = true; continue; }
                if (c == '>' && inTag) { inTag = false; continue; }
                if (!inTag) sb.Append(c);
            }
            return sb.ToString();
        }

        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < text.Length)
            {
                while (i < text.Length && Fold(text[i]) == null) i++;
                if (i >= text.Length) break;
                int start = i;
                var sb = new StringBuilder();
                while (i < text.Length) { var f = Fold(text[i]); if (f == null) break; sb.Append(f); i++; }
                tokens.Add(new Token(sb.ToString(), start, i));
            }
            return tokens;
        }

        /// <summary>Todas as citações, sem sobreposição. Nomes mais longos têm prioridade.</summary>
        public static List<NameMention> Find(string text, IEnumerable<NamedPlayer> players)
        {
            var result = new List<NameMention>();
            if (string.IsNullOrEmpty(text) || players == null) return result;
            var tokens = Tokenize(text);
            var used = new bool[tokens.Count];

            var ordered = new List<(byte id, string compact)>();
            foreach (var p in players)
            {
                string c = Compact(p.Name);
                if (c.Length > 0) ordered.Add((p.PlayerId, c));
            }
            ordered.Sort((a, b) => b.compact.Length.CompareTo(a.compact.Length));

            foreach (var (id, compact) in ordered)
            {
                for (int i = 0; i < tokens.Count; i++)
                {
                    if (used[i]) continue;
                    var sb = new StringBuilder();
                    for (int j = i; j < tokens.Count && !used[j]; j++)
                    {
                        sb.Append(tokens[j].Text);
                        if (sb.Length > compact.Length) break;
                        if (sb.Length == compact.Length)
                        {
                            if (string.Equals(sb.ToString(), compact, StringComparison.Ordinal))
                            {
                                for (int k = i; k <= j; k++) used[k] = true;
                                result.Add(new NameMention(id, tokens[i].Start, tokens[j].End));
                                i = j;
                            }
                            break;
                        }
                    }
                }
            }
            result.Sort((a, b) => a.Start.CompareTo(b.Start));
            return result;
        }

        /// <summary>Substitui cada trecho citado por <paramref name="replacement"/>.</summary>
        public static string Replace(string text, IReadOnlyList<NameMention> mentions, string replacement)
        {
            if (mentions == null || mentions.Count == 0) return text;
            var sorted = new List<NameMention>(mentions);
            sorted.Sort((a, b) => b.Start.CompareTo(a.Start));
            var sb = new StringBuilder(text);
            foreach (var m in sorted) sb.Remove(m.Start, m.End - m.Start).Insert(m.Start, replacement);
            return sb.ToString();
        }

        /// <summary>Forma canônica da mensagem inteira (para detectar duplicatas).</summary>
        public static string Canonical(string text)
        {
            var sb = new StringBuilder();
            foreach (var t in Tokenize(text ?? "")) { if (sb.Length > 0) sb.Append(' '); sb.Append(t.Text); }
            return sb.ToString();
        }
    }
}
