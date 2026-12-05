// 小さな JSON の読み書き（設定ファイル用）。
// 値は Dictionary<string, object> / List<object> / string / double / bool / null で表す。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LumiTap
{
    public static class Json
    {
        public static object Parse(string s)
        {
            var p = new Parser(s);
            p.Ws();
            var v = p.Value();
            p.Ws();
            if (p.I < s.Length) throw new FormatException("JSON の末尾に余分な文字があります");
            return v;
        }

        sealed class Parser
        {
            readonly string s;
            public int I;
            public Parser(string s) { this.s = s ?? ""; if (this.s.Length > 0 && this.s[0] == '﻿') I = 1; }

            public void Ws() { while (I < s.Length && char.IsWhiteSpace(s[I])) I++; }

            Exception Err(string m) { return new FormatException(m + "（位置 " + I + "）"); }

            public object Value()
            {
                if (I >= s.Length) throw Err("JSON が途中で終わっています");
                char c = s[I];
                if (c == '{') return Obj();
                if (c == '[') return Arr();
                if (c == '"') return Str();
                if (c == 't' && Match("true")) return true;
                if (c == 'f' && Match("false")) return false;
                if (c == 'n' && Match("null")) return null;
                return Num();
            }

            bool Match(string w)
            {
                if (string.CompareOrdinal(s, I, w, 0, w.Length) == 0) { I += w.Length; return true; }
                throw Err("不正な値");
            }

            Dictionary<string, object> Obj()
            {
                var d = new Dictionary<string, object>();
                I++; Ws();
                if (I < s.Length && s[I] == '}') { I++; return d; }
                for (;;)
                {
                    Ws();
                    if (I >= s.Length || s[I] != '"') throw Err("キーがありません");
                    string k = Str();
                    Ws();
                    if (I >= s.Length || s[I] != ':') throw Err(": がありません");
                    I++; Ws();
                    d[k] = Value();
                    Ws();
                    if (I < s.Length && s[I] == ',') { I++; continue; }
                    if (I < s.Length && s[I] == '}') { I++; return d; }
                    throw Err(", か } がありません");
                }
            }

            List<object> Arr()
            {
                var a = new List<object>();
                I++; Ws();
                if (I < s.Length && s[I] == ']') { I++; return a; }
                for (;;)
                {
                    Ws();
                    a.Add(Value());
                    Ws();
                    if (I < s.Length && s[I] == ',') { I++; continue; }
                    if (I < s.Length && s[I] == ']') { I++; return a; }
                    throw Err(", か ] がありません");
                }
            }

            string Str()
            {
                I++;
                var sb = new StringBuilder();
                while (I < s.Length)
                {
                    char c = s[I++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (I >= s.Length) break;
                    char e = s[I++];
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
                            if (I + 4 > s.Length) throw Err("不正な \\u");
                            sb.Append((char)int.Parse(s.Substring(I, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            I += 4;
                            break;
                        default: throw Err("不正なエスケープ");
                    }
                }
                throw Err("文字列が閉じていません");
            }

            object Num()
            {
                int st = I;
                while (I < s.Length && "+-0123456789.eE".IndexOf(s[I]) >= 0) I++;
                if (st == I) throw Err("不正な文字");
                double d;
                if (!double.TryParse(s.Substring(st, I - st), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw Err("不正な数値");
                return d;
            }
        }

        public static string Stringify(object v)
        {
            var sb = new StringBuilder();
            Write(sb, v, 0);
            return sb.ToString();
        }

        static void Indent(StringBuilder sb, int n) { sb.Append('\n'); sb.Append(' ', n * 2); }

        static void Write(StringBuilder sb, object v, int depth)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string) { WriteStr(sb, (string)v); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is double || v is int || v is long || v is float)
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
                if (Math.Abs(d - Math.Round(d)) < 1e-9 && Math.Abs(d) < 1e15) sb.Append(((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture));
                else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            var dict = v as IDictionary<string, object>;
            if (dict != null)
            {
                if (dict.Count == 0) { sb.Append("{}"); return; }
                sb.Append('{');
                bool first = true;
                foreach (var kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Indent(sb, depth + 1);
                    WriteStr(sb, kv.Key);
                    sb.Append(": ");
                    Write(sb, kv.Value, depth + 1);
                }
                Indent(sb, depth);
                sb.Append('}');
                return;
            }
            var list = v as System.Collections.IList;
            if (list != null)
            {
                if (list.Count == 0) { sb.Append("[]"); return; }
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    Indent(sb, depth + 1);
                    Write(sb, list[i], depth + 1);
                }
                Indent(sb, depth);
                sb.Append(']');
                return;
            }
            WriteStr(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        static void WriteStr(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
