using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ProtoBridge
{
    /// <summary>JSON の数値。int / decimal / double のどれで読むかは契約の型で決まるので、元の文字のまま持つ</summary>
    public sealed class JsonNumber
    {
        internal JsonNumber(string text) => Text = text;

        public string Text { get; }

        public override string ToString() => Text;

        internal bool TryToDouble(out double value)
        {
            // 桁あふれは .NET Framework では失敗、新しい .NET では Infinity になる
            return double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsInfinity(value);
        }
    }

    /// <summary>JSON の文字列を読む（RFC 8259）。値の種類ごとに 1 メソッド</summary>
    internal sealed class JsonParser
    {
        private readonly string _json;
        private int _pos;
        private int _depth;

        public JsonParser(string json) => _json = json ?? throw new ArgumentNullException(nameof(json));

        public object? ParseDocument()
        {
            var value = ParseValue();
            SkipWhitespace();
            if (_pos < _json.Length) throw Error("余分な文字があります");
            return value;
        }

        private object? ParseValue()
        {
            SkipWhitespace();
            if (_pos >= _json.Length) throw Error("途中で終わっています");
            switch (_json[_pos])
            {
                case '{': return ParseObject();
                case '[': return ParseArray();
                case '"': return ParseString();
                case 't': return ParseWord("true", true);
                case 'f': return ParseWord("false", false);
                case 'n': return ParseWord("null", null);
                default: return ParseNumber();
            }
        }

        private Dictionary<string, object?> ParseObject()
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            Enter();
            if (!TryTake('}'))
            {
                do
                {
                    SkipWhitespace();
                    if (_pos >= _json.Length || _json[_pos] != '"') throw Error("名前が必要です");
                    var name = ParseString();
                    if (!TryTake(':')) throw Error("':' が必要です");
                    result[name] = ParseValue();
                }
                while (TryTake(','));
                if (!TryTake('}')) throw Error("',' か '}' が必要です");
            }
            _depth--;
            return result;
        }

        private List<object?> ParseArray()
        {
            var result = new List<object?>();
            Enter();
            if (!TryTake(']'))
            {
                do result.Add(ParseValue());
                while (TryTake(','));
                if (!TryTake(']')) throw Error("',' か ']' が必要です");
            }
            _depth--;
            return result;
        }

        private void Enter()
        {
            _pos++;
            if (++_depth > Json.MaxDepth) throw Error("入れ子が深すぎます");
        }

        private string ParseString()
        {
            var start = ++_pos;
            while (_pos < _json.Length && _json[_pos] != '"' && _json[_pos] != '\\' && _json[_pos] >= 0x20) _pos++;
            var text = new StringBuilder(_json, start, _pos - start, Math.Max(16, _pos - start));
            while (_pos < _json.Length)
            {
                var c = _json[_pos++];
                if (c == '"') return text.ToString();
                if (c < 0x20) throw Error("文字列の中に制御文字があります");
                text.Append(c == '\\' ? ParseEscape() : c);
            }
            throw Error("文字列が閉じていません");
        }

        private char ParseEscape()
        {
            var c = _pos < _json.Length ? _json[_pos++] : '\0';
            switch (c)
            {
                case '"':
                case '\\':
                case '/': return c;
                case 'b': return '\b';
                case 'f': return '\f';
                case 'n': return '\n';
                case 'r': return '\r';
                case 't': return '\t';
                case 'u':
                    if (_pos + 4 <= _json.Length &&
                        ushort.TryParse(_json.Substring(_pos, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                    {
                        _pos += 4;
                        return (char)code;
                    }
                    break;
            }
            throw Error("'\\' の後が正しくありません");
        }

        private JsonNumber ParseNumber()
        {
            var start = _pos;
            if (Peek() == '-') _pos++;
            if (Peek() == '0') _pos++;
            else TakeDigits();
            if (Peek() == '.')
            {
                _pos++;
                TakeDigits();
            }
            if (Peek() == 'e' || Peek() == 'E')
            {
                _pos++;
                if (Peek() == '+' || Peek() == '-') _pos++;
                TakeDigits();
            }
            return new JsonNumber(_json.Substring(start, _pos - start));
        }

        private void TakeDigits()
        {
            var start = _pos;
            while (Peek() >= '0' && Peek() <= '9') _pos++;
            if (_pos == start) throw Error("値が正しくありません");
        }

        private object? ParseWord(string word, object? value)
        {
            if (string.CompareOrdinal(_json, _pos, word, 0, word.Length) != 0) throw Error("値が正しくありません");
            _pos += word.Length;
            return value;
        }

        private char Peek() => _pos < _json.Length ? _json[_pos] : '\0';

        private bool TryTake(char expected)
        {
            SkipWhitespace();
            if (Peek() != expected) return false;
            _pos++;
            return true;
        }

        private void SkipWhitespace()
        {
            while (_pos < _json.Length && (_json[_pos] == ' ' || _json[_pos] == '\t' || _json[_pos] == '\n' || _json[_pos] == '\r')) _pos++;
        }

        private JsonException Error(string message) => new JsonException($"JSON が正しくありません（{_pos + 1} 文字目）: {message}");
    }
}
