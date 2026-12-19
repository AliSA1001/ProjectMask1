using System.Collections.Generic;
using System.Text;

// TextMeshPro flips arabic text around but it does not join the letters, so a normal string comes out
// as a row of separate shapes. This swaps every letter for the shape it should have in its spot in the
// word (start, middle, end or on its own) and then TMP draws it right.
// Anything that is not an arabic letter goes through untouched, so english text is safe to pass in
public static class ArabicText
{
    private struct Letter
    {
        public char isolated;
        public char final;
        public char initial;
        public char medial;
        public bool joinsNext; // alef, dal, ra and friends never hold hands with the letter after them

        // two shapes only
        public Letter(char isolated, char final)
        {
            this.isolated = isolated;
            this.final = final;
            initial = isolated;
            medial = final;
            joinsNext = false;
        }

        // all four shapes
        public Letter(char isolated, char final, char initial, char medial)
        {
            this.isolated = isolated;
            this.final = final;
            this.initial = initial;
            this.medial = medial;
            joinsNext = true;
        }
    }

    private const char Lam = 'ل';

    private static readonly Dictionary<char, Letter> Letters = new Dictionary<char, Letter>
    {
        { 'ء', new Letter('ﺀ', 'ﺀ') },                                     // hamza
        { 'آ', new Letter('ﺁ', 'ﺂ') },                                     // alef madda
        { 'أ', new Letter('ﺃ', 'ﺄ') },                                     // alef hamza above
        { 'ؤ', new Letter('ﺅ', 'ﺆ') },                                     // waw hamza
        { 'إ', new Letter('ﺇ', 'ﺈ') },                                     // alef hamza below
        { 'ئ', new Letter('ﺉ', 'ﺊ', 'ﺋ', 'ﺌ') },                 // yeh hamza
        { 'ا', new Letter('ﺍ', 'ﺎ') },                                     // alef
        { 'ب', new Letter('ﺏ', 'ﺐ', 'ﺑ', 'ﺒ') },                 // beh
        { 'ة', new Letter('ﺓ', 'ﺔ') },                                     // teh marbuta
        { 'ت', new Letter('ﺕ', 'ﺖ', 'ﺗ', 'ﺘ') },                 // teh
        { 'ث', new Letter('ﺙ', 'ﺚ', 'ﺛ', 'ﺜ') },                 // theh
        { 'ج', new Letter('ﺝ', 'ﺞ', 'ﺟ', 'ﺠ') },                 // jeem
        { 'ح', new Letter('ﺡ', 'ﺢ', 'ﺣ', 'ﺤ') },                 // hah
        { 'خ', new Letter('ﺥ', 'ﺦ', 'ﺧ', 'ﺨ') },                 // khah
        { 'د', new Letter('ﺩ', 'ﺪ') },                                     // dal
        { 'ذ', new Letter('ﺫ', 'ﺬ') },                                     // thal
        { 'ر', new Letter('ﺭ', 'ﺮ') },                                     // reh
        { 'ز', new Letter('ﺯ', 'ﺰ') },                                     // zain
        { 'س', new Letter('ﺱ', 'ﺲ', 'ﺳ', 'ﺴ') },                 // seen
        { 'ش', new Letter('ﺵ', 'ﺶ', 'ﺷ', 'ﺸ') },                 // sheen
        { 'ص', new Letter('ﺹ', 'ﺺ', 'ﺻ', 'ﺼ') },                 // sad
        { 'ض', new Letter('ﺽ', 'ﺾ', 'ﺿ', 'ﻀ') },                 // dad
        { 'ط', new Letter('ﻁ', 'ﻂ', 'ﻃ', 'ﻄ') },                 // tah
        { 'ظ', new Letter('ﻅ', 'ﻆ', 'ﻇ', 'ﻈ') },                 // zah
        { 'ع', new Letter('ﻉ', 'ﻊ', 'ﻋ', 'ﻌ') },                 // ain
        { 'غ', new Letter('ﻍ', 'ﻎ', 'ﻏ', 'ﻐ') },                 // ghain
        { 'ف', new Letter('ﻑ', 'ﻒ', 'ﻓ', 'ﻔ') },                 // feh
        { 'ق', new Letter('ﻕ', 'ﻖ', 'ﻗ', 'ﻘ') },                 // qaf
        { 'ك', new Letter('ﻙ', 'ﻚ', 'ﻛ', 'ﻜ') },                 // kaf
        { 'ل', new Letter('ﻝ', 'ﻞ', 'ﻟ', 'ﻠ') },                 // lam
        { 'م', new Letter('ﻡ', 'ﻢ', 'ﻣ', 'ﻤ') },                 // meem
        { 'ن', new Letter('ﻥ', 'ﻦ', 'ﻧ', 'ﻨ') },                 // noon
        { 'ه', new Letter('ﻩ', 'ﻪ', 'ﻫ', 'ﻬ') },                 // heh
        { 'و', new Letter('ﻭ', 'ﻮ') },                                     // waw
        { 'ى', new Letter('ﻯ', 'ﻰ') },                                     // alef maksura
        { 'ي', new Letter('ﻱ', 'ﻲ', 'ﻳ', 'ﻴ') },                 // yeh
    };

    public static bool HasArabic(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if (Arabic(c)) return true;
        return false;
    }

    // for a TMP text with isRightToLeftText on. TMP lays the letters down from the right, so numbers and english
    // words would come out backwards: they are turned around here once, and come out the right way.
    // Brackets are swapped for the same reason. Rich text tags like <color> stay as they are
    public static string RightToLeft(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        string s = Shape(text);
        StringBuilder result = new StringBuilder(s.Length);
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '<')
            {
                int close = s.IndexOf('>', i);
                if (close > i)
                {
                    result.Append(s, i, close - i + 1);
                    i = close + 1;
                    continue;
                }
            }
            bool sign = (c == '+' || c == '-') && i + 1 < s.Length && char.IsDigit(s[i + 1]);
            if (sign || LeftToRight(c))
            {
                // the run ends at its last number or latin letter, a space or a dot between two of them belongs to it
                int end = i + 1;
                for (int j = i + 1; j < s.Length; j++)
                {
                    if (LeftToRight(s[j])) end = j + 1;
                    else if (!InsideRun(s[j])) break;
                }
                // a number keeps the word before it on the same line: "loses 1" never breaks in two
                int space = result.Length - 1, word = space - 1;
                while (word >= 0 && result[word] != ' ' && result[word] != '>') word--;
                bool glue = space > 0 && result[space] == ' ' && word < space - 1 && (word < 0 || result[word] == ' ') && Arabic(result[space - 1]);
                if (glue) result.Insert(word + 1, "<nobr>");
                for (int k = end - 1; k >= i; k--) result.Append(s[k]);
                if (glue) result.Append("</nobr>");
                i = end;
                continue;
            }
            result.Append(Mirror(c));
            i++;
        }
        return result.ToString();
    }

    private static bool LeftToRight(char c) => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

    private static bool Arabic(char c) => (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFEFC');

    private static bool InsideRun(char c) => c == ' ' || c == '.' || c == ',' || c == ':' || c == '/' || c == '-' || c == '+' || c == '\'';

    private static char Mirror(char c)
    {
        switch (c)
        {
            case '(': return ')';
            case ')': return '(';
            case '[': return ']';
            case ']': return '[';
            case '«': return '»';
            case '»': return '«';
            default: return c;
        }
    }

    public static string Shape(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        StringBuilder result = new StringBuilder(text.Length);

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!Letters.TryGetValue(c, out Letter letter))
            {
                result.Append(c);
                continue;
            }

            bool joinedBefore = JoinsNext(PreviousLetter(text, i));
            int nextIndex = NextIndex(text, i);
            char next = nextIndex >= 0 ? text[nextIndex] : '\0';

            // lam followed by alef is written as one shape, not two
            if (c == Lam && IsAlef(next))
            {
                result.Append(LamAlef(next, joinedBefore));
                i = nextIndex;
                continue;
            }

            bool joinedAfter = letter.joinsNext && Letters.ContainsKey(next);

            if (joinedBefore && joinedAfter) result.Append(letter.medial);
            else if (joinedBefore) result.Append(letter.final);
            else if (joinedAfter) result.Append(letter.initial);
            else result.Append(letter.isolated);
        }

        return result.ToString();
    }

    // marks sitting on top of a letter don't break the word, step over them
    private static bool IsMark(char c)
    {
        return (c >= 'ً' && c <= 'ٟ') || c == 'ـ' || c == 'ٰ';
    }

    private static char PreviousLetter(string text, int index)
    {
        for (int i = index - 1; i >= 0; i--)
        {
            if (IsMark(text[i])) continue;
            return text[i];
        }
        return '\0';
    }

    private static int NextIndex(string text, int index)
    {
        for (int i = index + 1; i < text.Length; i++)
        {
            if (IsMark(text[i])) continue;
            return i;
        }
        return -1;
    }

    private static bool JoinsNext(char c)
    {
        return Letters.TryGetValue(c, out Letter letter) && letter.joinsNext;
    }

    private static bool IsAlef(char c)
    {
        return c == 'ا' || c == 'آ' || c == 'أ' || c == 'إ';
    }

    private static char LamAlef(char alef, bool joinedBefore)
    {
        switch (alef)
        {
            case 'آ': return joinedBefore ? 'ﻶ' : 'ﻵ';
            case 'أ': return joinedBefore ? 'ﻸ' : 'ﻷ';
            case 'إ': return joinedBefore ? 'ﻺ' : 'ﻹ';
            default: return joinedBefore ? 'ﻼ' : 'ﻻ';
        }
    }
}
