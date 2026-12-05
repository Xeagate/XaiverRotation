using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Reads a small, literal-only opener notation. It never compiles or runs pasted source.</summary>
public static class XaiverPrOpenerText
{
    public const int MaxChars = 48_000;
    public sealed record Result(XaiverTimelineDraft Draft, int GcdCount, int WeaveCount, int CountdownCount,
        int VerificationCount);
    private readonly record struct Literal(uint Row, bool Gcd, bool Self, bool Verify, int Line);
    private readonly record struct Token(string Text, int Line, bool Quoted = false);

    public static Result Parse(string source, double assumedGcdSeconds)
    {
        if (string.IsNullOrWhiteSpace(source) || source.Length > MaxChars)
            throw new FormatException("請貼上不超過 48,000 字元的起手文字。");
        if (!double.IsFinite(assumedGcdSeconds) || assumedGcdSeconds is < 1.5 or > 3.5)
            throw new FormatException("匯入用的公冷長度須在 1.50–3.50 秒內。");
        return new Reader(source, Math.Round(assumedGcdSeconds, 3)).Read();
    }

    private sealed class Reader(string source, double assumedGcd)
    {
        private readonly Lexer lex = new(source);
        private readonly List<Literal> sequence = [];
        private readonly List<(uint Ms, Literal Skill)> countdown = [];
        private string title = "匯入的自訂起手";
        private bool gotName, gotSequence, gotCountdown;
        private int lastLine = 1;

        public Result Read()
        {
            if (Is("new"))
            {
                ReadSequence("");
                gotSequence = true;
            }
            else ReadDocument();
            Expect("");
            if (!gotSequence || sequence.Count == 0)
                throw Error(lastLine, "需要非空的 InCombatSequence 或由 new PAction(...) 組成的清單。");

            var draft = XaiverTimelineDraft.NewOpener();
            draft.Root["title"] = title;
            var opener = (JsonArray)draft.Root["opener"]!;
            var pre = (JsonArray)draft.Root["countdown"]!;
            JsonArray? weaves = null;
            var weaveCount = 0;
            var verifyCount = 0;
            foreach (var skill in sequence)
            {
                if (skill.Verify) verifyCount++;
                if (skill.Gcd)
                {
                    if (opener.Count == 100) throw Error(skill.Line, "最多匯入 100 格 GCD。");
                    weaves = [];
                    opener.Add(new JsonObject
                    {
                        ["gcd"] = Label(skill.Row), ["actionId"] = skill.Row, ["self"] = skill.Self,
                        ["gcdSeconds"] = assumedGcd, ["weaves"] = weaves,
                        ["importRequiresVerification"] = skill.Verify,
                    });
                    continue;
                }
                if (weaves is null)
                    throw Error(skill.Line, "不支援第一格 GCD 前的 0G 插技；不會移到倒數或後續 GCD。");
                var shortCycle = XaiverWeaveBudget.IsShortCycle((float)assumedGcd);
                var limit = shortCycle ? 1 : 2;
                if (weaves.Count >= limit)
                    throw Error(skill.Line, $"GCD {opener.Count} 依所選公冷長度最多容納 {limit} 筆插技。");
                var offset = weaves.Count == 0 ? .7 : 1.4;
                var remaining = (float)(assumedGcd - offset);
                var meetsBudget = XaiverWeaveBudget.CanWeave(weaves.Count, remaining, shortCycle) ||
                    (shortCycle && skill.Row is 36979 or 36980 &&
                     XaiverMachinistLivePolicy.CanWeaveOverheatDamage(weaves.Count, remaining, 0f));
                if (!meetsBudget)
                    throw Error(skill.Line, $"GCD {opener.Count} 的預設插技偏移 {offset:0.00} 秒與公冷長度不相容；請修正估計公冷或改用欄位編輯。");
                // Default offsets are character-independent estimates; users review each slot in the fields view.
                weaves.Add(new JsonObject
                {
                    ["name"] = Label(skill.Row), ["actionId"] = skill.Row, ["self"] = skill.Self,
                    ["offsetSeconds"] = offset, ["importRequiresVerification"] = skill.Verify,
                });
                weaveCount++;
            }
            foreach (var (remaining, skill) in countdown)
            {
                if (skill.Verify) verifyCount++;
                pre.Add(new JsonObject
                {
                    ["name"] = Label(skill.Row), ["actionId"] = skill.Row, ["secondsRemaining"] = remaining / 1000d,
                    ["precast"] = skill.Gcd, ["importRequiresVerification"] = skill.Verify,
                });
            }
            draft.Root["durationSeconds"] = Math.Max(45, Math.Ceiling(opener.Count * assumedGcd));
            // Keep the source verification intent as inert metadata. Native assertions alone do not
            // make a foreign verifier equivalent, and this output is never armed by an import.
            draft.Root["executeOpener"] = false;
            draft.Validate();
            return new(draft, opener.Count, weaveCount, countdown.Count, verifyCount);
        }

        private void ReadDocument()
        {
            while (Eat("using")) { QualifiedName(); Expect(";"); }
            var namespaceBlock = false;
            if (Eat("namespace"))
            {
                QualifiedName();
                namespaceBlock = !Eat(";");
                if (namespaceBlock) Expect("{");
            }
            Expect("public");
            Eat("sealed");
            Expect("class");
            Identifier();
            Expect(":");
            Expect("IOpener");
            Expect("{");
            while (!Eat("}"))
            {
                Expect("public");
                if (Eat("string"))
                {
                    if (gotName) Fail("OpenerName 不可重複宣告。");
                    Expect("OpenerName"); Expect("=>");
                    var name = Take();
                    if (!name.Quoted || string.IsNullOrWhiteSpace(name.Text) || name.Text.Trim().Length > 120)
                        throw Error(name.Line, "OpenerName 必須是長度 1–120 的引號文字，以免播放時遭截斷。");
                    if (name.Text.Any(char.IsControl))
                        throw Error(name.Line, "OpenerName 不可包含控制字元。");
                    title = name.Text.Trim();
                    Expect(";");
                    gotName = true;
                }
                else if (Eat("List"))
                {
                    if (gotSequence) Fail("InCombatSequence 不可重複宣告。");
                    Expect("<"); Expect("PAction"); Expect(">"); Expect("InCombatSequence"); Expect("=>");
                    Expect("new"); Expect("("); Expect(")"); Expect("{");
                    ReadSequence("}"); Expect("}"); Expect(";");
                    gotSequence = true;
                }
                else if (Eat("void"))
                {
                    if (gotCountdown) Fail("InitializeCountdown 不可重複宣告。");
                    ReadCountdown();
                    gotCountdown = true;
                }
                else Fail("只支援 OpenerName、InCombatSequence 和 InitializeCountdown 的固定寫法。");
            }
            if (namespaceBlock) Expect("}");
        }

        private void ReadSequence(string end)
        {
            while (!Is(end))
            {
                if (sequence.Count == 300) Fail("最多匯入 300 筆起手技能。");
                sequence.Add(Action());
                if (!Eat(",") && !Is(end)) Fail("技能項目之間需要逗號。");
            }
        }

        private Literal Action()
        {
            var line = lex.Peek().Line;
            Expect("new"); Expect("PAction"); Expect("(");
            var row = UInt();
            if (row is 0 or >= 1_000_000) throw Error(line, "技能 ID 必須介於 1 與 999999。");
            Expect(","); Expect("ActionType"); Expect(".");
            var gcd = Eat("Gcd");
            if (!gcd) Expect("OffGcd");
            Expect(","); Expect("ActionTargetType"); Expect(".");
            var self = Eat("Self");
            if (!self) Expect("Target");
            Expect(")");
            var verify = false;
            if (Eat("{"))
            {
                Expect("RequiresVerification"); Expect("=");
                verify = Eat("true");
                if (!verify) Expect("false");
                Eat(",");
                Expect("}");
            }
            return new(row, gcd, self, verify, line);
        }

        private void ReadCountdown()
        {
            Expect("InitializeCountdown"); Expect("("); Expect("CountDownHandler");
            var handler = Identifier(); Expect(")"); Expect("{");
            var aliases = new Dictionary<string, Literal>(StringComparer.Ordinal);
            var used = new HashSet<string>(StringComparer.Ordinal);
            var starts = new HashSet<uint>();
            while (!Eat("}"))
            {
                if (Eat("var"))
                {
                    var name = Identifier();
                    Expect("=");
                    if (aliases.Count == 40) Fail("倒數技能宣告超過限制。");
                    if (!aliases.TryAdd(name, Action())) Fail("倒數技能變數不可重複宣告。");
                    Expect(";");
                    continue;
                }
                Expect(handler); Expect("."); Expect("AddAction"); Expect("(");
                var remaining = UInt(); Expect(",");
                Literal skill;
                if (Is("new")) skill = Action();
                else
                {
                    var name = Identifier();
                    if (!aliases.TryGetValue(name, out skill)) Fail("倒數使用的技能尚未宣告。");
                    used.Add(name);
                }
                Expect(")"); Expect(";");
                if (remaining is <= 50 or > 120_000)
                    throw Error(lastLine, "倒數毫秒須大於 50 且不得超過 120000。");
                if (skill.Gcd == skill.Self)
                    throw Error(skill.Line, "倒數只接受對自身的 OffGcd，或對敵方目標的 Gcd 預讀。");
                if (countdown.Count == 20) throw Error(lastLine, "最多匯入 20 筆倒數。");
                if (!starts.Add(remaining)) throw Error(lastLine, "同一倒數時間不可安排兩個動作。");
                countdown.Add((remaining, skill));
            }
            var unused = aliases.Keys.FirstOrDefault(n => !used.Contains(n));
            if (unused is not null)
                throw Error(aliases[unused].Line, $"倒數技能「{unused}」未交給 AddAction，不會省略匯入。");
        }

        private void QualifiedName()
        {
            Identifier();
            while (Eat(".")) Identifier();
        }

        private string Identifier()
        {
            var token = Take();
            if (token.Quoted || token.Text.Length == 0 || token.Text[0] != '_' && !char.IsLetter(token.Text[0]))
                throw Error(token.Line, "需要識別名稱。");
            return token.Text;
        }

        private uint UInt()
        {
            var token = Take();
            if (token.Quoted || !uint.TryParse(token.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                throw Error(token.Line, "只接受十進位整數常值，不接受變數、運算式或方法呼叫。");
            return value;
        }

        private bool Is(string text) => lex.Peek() is { Quoted: false } token && token.Text == text;
        private bool Eat(string text) { if (!Is(text)) return false; Take(); return true; }
        private void Expect(string text)
        {
            if (!Eat(text)) Fail(text.Length == 0 ? "出現未支援的語句。" : $"需要「{text}」，不支援其他寫法。");
        }
        private Token Take() { var next = lex.Take(); lastLine = next.Line; return next; }
        private void Fail(string message) => throw Error(lex.Peek().Line, message);
    }

    private sealed class Lexer(string source)
    {
        private int index, line = 1;
        private Token? next;

        public Token Peek() => next ??= Scan();
        public Token Take() { var token = Peek(); next = null; return token; }

        private Token Scan()
        {
            while (index < source.Length)
            {
                var c = source[index];
                if (index == 0 && c == '\uFEFF') { index++; continue; }
                if (IsLineBreak(c)) { Advance(); continue; }
                if (char.IsWhiteSpace(c)) { index++; continue; }
                if (c == '/' && index + 1 < source.Length)
                {
                    if (source[index + 1] == '/')
                    {
                        index += 2;
                        while (index < source.Length && !IsLineBreak(source[index])) index++;
                        continue;
                    }
                    if (source[index + 1] == '*')
                    {
                        SkipBlockComment();
                        continue;
                    }
                }
                break;
            }
            if (index == source.Length) return new("", line);
            var start = index++;
            var first = source[start];
            if (first == '"')
            {
                while (index < source.Length && source[index] is not ('"' or '\\') && !IsLineBreak(source[index])) index++;
                if (index == source.Length || source[index] != '"')
                    throw Error(line, "只支援單行且不含跳脫字元的引號文字。");
                return new(source[(start + 1)..index++], line, Quoted: true);
            }
            if (first == '=' && index < source.Length && source[index] == '>')
            { index++; return new("=>", line); }
            if (first == '_' || char.IsLetterOrDigit(first))
            {
                while (index < source.Length && (source[index] == '_' || char.IsLetterOrDigit(source[index]))) index++;
                return new(source[start..index], line);
            }
            if (first is '.' or ';' or ':' or '{' or '}' or '(' or ')' or '<' or '>' or ',' or '=')
                return new(first.ToString(), line);
            throw Error(line, "出現未支援的符號或程式碼；只讀取固定字面格式。");
        }

        private static bool IsLineBreak(char c) => c is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029';

        private void Advance()
        {
            var c = source[index++];
            if (c == '\r' && index < source.Length && source[index] == '\n') index++;
            if (IsLineBreak(c)) line++;
        }

        private void SkipBlockComment()
        {
            var startLine = line;
            index += 2;
            while (index < source.Length)
            {
                if (source[index] == '*' && index + 1 < source.Length && source[index + 1] == '/')
                { index += 2; return; }
                Advance();
            }
            throw Error(startLine, "區塊註解未關閉。");
        }
    }

    private static string Label(uint row) => $"技能 #{row}";
    private static FormatException Error(int line, string text) => new($"第 {line} 行：{text}");
}
