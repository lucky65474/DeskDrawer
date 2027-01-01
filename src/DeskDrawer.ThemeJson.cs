using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// v105 batch 3: strict JSON reader for theme packs (no external libs, .NET 4.0 / C# 5 compatible).
// Objects keep insertion order not required; duplicate keys and trailing garbage are rejected on purpose.
sealed class JVal
{
    public int Kind; // 0 null, 1 bool, 2 number, 3 string, 4 array, 5 object
    public bool B;
    public double N;
    public string S;
    public List<JVal> A;
    public Dictionary<string, JVal> O;

    public JVal Get(string key)
    {
        if (O == null || key == null) return null;
        JVal v;
        return O.TryGetValue(key, out v) ? v : null;
    }
    public bool Has(string key)
    {
        return O != null && key != null && O.ContainsKey(key);
    }
}

static class JParse
{
    public static JVal Parse(string text)
    {
        if (text == null) throw new FormatException("empty json");
        P p = new P();
        p.S = text;
        p.I = 0;
        if (p.S.Length > 0 && p.S[0] == '\uFEFF') p.I = 1;
        p.Ws();
        JVal v = p.Value();
        p.Ws();
        if (p.I < p.S.Length) throw new FormatException("trailing characters at " + p.I);
        return v;
    }

    public static string Esc(string s)
    {
        if (s == null) return "";
        StringBuilder sb = new StringBuilder(s.Length + 8);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '"') sb.Append("\\\"");
            else if (c == '\\') sb.Append("\\\\");
            else if (c == '\n') sb.Append("\\n");
            else if (c == '\r') sb.Append("\\r");
            else if (c == '\t') sb.Append("\\t");
            else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    sealed class P
    {
        public string S;
        public int I;

        public void Ws()
        {
            while (I < S.Length && (S[I] == ' ' || S[I] == '\t' || S[I] == '\r' || S[I] == '\n')) I++;
        }

        public JVal Value()
        {
            Ws();
            if (I >= S.Length) throw new FormatException("unexpected end of json");
            char c = S[I];
            if (c == '{') return Obj();
            if (c == '[') return Arr();
            if (c == '"')
            {
                JVal v = new JVal();
                v.Kind = 3; v.S = Str();
                return v;
            }
            if (c == 't' && Match("true"))
            {
                JVal v = new JVal(); v.Kind = 1; v.B = true; return v;
            }
            if (c == 'f' && Match("false"))
            {
                JVal v = new JVal(); v.Kind = 1; v.B = false; return v;
            }
            if (c == 'n' && Match("null"))
            {
                JVal v = new JVal(); v.Kind = 0; return v;
            }
            if (c == '-' || (c >= '0' && c <= '9')) return Num();
            throw new FormatException("unexpected character '" + c + "' at " + I);
        }

        bool Match(string w)
        {
            if (I + w.Length <= S.Length && string.CompareOrdinal(S, I, w, 0, w.Length) == 0)
            {
                I += w.Length;
                return true;
            }
            return false;
        }

        JVal Obj()
        {
            I++;
            JVal v = new JVal();
            v.Kind = 5;
            v.O = new Dictionary<string, JVal>(StringComparer.Ordinal);
            Ws();
            if (I < S.Length && S[I] == '}') { I++; return v; }
            while (true)
            {
                Ws();
                if (I >= S.Length || S[I] != '"') throw new FormatException("object key expected at " + I);
                string k = Str();
                Ws();
                if (I >= S.Length || S[I] != ':') throw new FormatException("':' expected at " + I);
                I++;
                JVal x = Value();
                if (v.O.ContainsKey(k)) throw new FormatException("duplicate key '" + k + "'");
                v.O[k] = x;
                Ws();
                if (I < S.Length && S[I] == ',') { I++; continue; }
                if (I < S.Length && S[I] == '}') { I++; return v; }
                throw new FormatException("',' or '}' expected at " + I);
            }
        }

        JVal Arr()
        {
            I++;
            JVal v = new JVal();
            v.Kind = 4;
            v.A = new List<JVal>();
            Ws();
            if (I < S.Length && S[I] == ']') { I++; return v; }
            while (true)
            {
                v.A.Add(Value());
                Ws();
                if (I < S.Length && S[I] == ',') { I++; continue; }
                if (I < S.Length && S[I] == ']') { I++; return v; }
                throw new FormatException("',' or ']' expected at " + I);
            }
        }

        string Str()
        {
            I++;
            StringBuilder sb = new StringBuilder();
            while (I < S.Length)
            {
                char c = S[I++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    if (I >= S.Length) break;
                    char e = S[I++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (I + 4 > S.Length) throw new FormatException("bad unicode escape");
                            int cp;
                            if (!int.TryParse(S.Substring(I, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out cp))
                                throw new FormatException("bad unicode escape");
                            sb.Append((char)cp);
                            I += 4;
                            break;
                        default:
                            throw new FormatException("bad escape \\" + e);
                    }
                }
                else if (c < 0x20) throw new FormatException("control character in string");
                else sb.Append(c);
            }
            throw new FormatException("unterminated string");
        }

        JVal Num()
        {
            int st = I;
            if (S[I] == '-') I++;
            if (I >= S.Length) throw new FormatException("bad number");
            if (S[I] == '0') I++;
            else if (S[I] >= '1' && S[I] <= '9')
            {
                while (I < S.Length && S[I] >= '0' && S[I] <= '9') I++;
            }
            else throw new FormatException("bad number at " + I);
            if (I < S.Length && S[I] == '.')
            {
                I++;
                if (I >= S.Length || S[I] < '0' || S[I] > '9') throw new FormatException("bad fraction");
                while (I < S.Length && S[I] >= '0' && S[I] <= '9') I++;
            }
            if (I < S.Length && (S[I] == 'e' || S[I] == 'E'))
            {
                I++;
                if (I < S.Length && (S[I] == '+' || S[I] == '-')) I++;
                if (I >= S.Length || S[I] < '0' || S[I] > '9') throw new FormatException("bad exponent");
                while (I < S.Length && S[I] >= '0' && S[I] <= '9') I++;
            }
            double d;
            if (!double.TryParse(S.Substring(st, I - st), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                throw new FormatException("bad number");
            JVal v = new JVal();
            v.Kind = 2; v.N = d;
            return v;
        }
    }
}
