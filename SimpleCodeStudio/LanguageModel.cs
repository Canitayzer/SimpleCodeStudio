using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SimpleCodeStudio
{
    // === 1. ИНФРАСТРУКТУРА UI ===
    public class VariableItem
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Type { get; set; }
    }

    // Вспомогательное исключение для реализации оператора return
    public class ReturnException : Exception
    {
        public object Value { get; }
        public ReturnException(object value) { Value = value; }
    }

    // === 2. ЛЕКСЕР (Токенизация) ===
    public enum TokenType
    {
        Keyword, Identifier, Number, String, Operator, Punctuation, EOF
    }

    public class Token
    {
        public TokenType Type;
        public string Value;
        public Token(TokenType type, string value) { Type = type; Value = value; }
    }

    public class Lexer
    {
        private string code;
        private int pos = 0;

        public Lexer(string code) { this.code = code; }

        public List<Token> Tokenize()
        {
            var tokens = new List<Token>();
            while (pos < code.Length)
            {
                char c = code[pos];
                if (char.IsWhiteSpace(c)) { pos++; continue; }

                // Однострочные комментарии
                if (c == '/' && pos + 1 < code.Length && code[pos + 1] == '/')
                {
                    while (pos < code.Length && code[pos] != '\n') pos++;
                    continue;
                }

                // Строки (поддержка " " и « »)
                if (c == '"' || c == '\u00AB') // « = \u00AB
                {
                    char closeQuote = c == '\u00AB' ? '\u00BB' : '"';
                    string str = "";
                    pos++;
                    while (pos < code.Length && code[pos] != closeQuote) { str += code[pos++]; }
                    pos++;
                    tokens.Add(new Token(TokenType.String, str));
                    continue;
                }

                // Числа
                if (char.IsDigit(c))
                {
                    string num = "";
                    while (pos < code.Length && char.IsDigit(code[pos])) { num += code[pos++]; }
                    tokens.Add(new Token(TokenType.Number, num));
                    continue;
                }

                // Идентификаторы и Ключевые слова
                if (char.IsLetter(c) || c == '_')
                {
                    string id = "";
                    while (pos < code.Length && (char.IsLetterOrDigit(code[pos]) || code[pos] == '_')) { id += code[pos++]; }
                    var keywords = new List<string> { "if", "else", "while", "fn", "return", "var", "print", "true", "false", "input" };
                    tokens.Add(new Token(keywords.Contains(id) ? TokenType.Keyword : TokenType.Identifier, id));
                    continue;
                }

                // Операторы из 2 символов
                if (pos + 1 < code.Length)
                {
                    string op2 = code.Substring(pos, 2);
                    if (op2 == "==" || op2 == "!=" || op2 == "<=" || op2 == ">=")
                    {
                        tokens.Add(new Token(TokenType.Operator, op2)); pos += 2; continue;
                    }
                }

                // Одиночные операторы и пунктуация
                if ("+-*/=<>".Contains(c)) { tokens.Add(new Token(TokenType.Operator, c.ToString())); pos++; continue; }
                if ("(){},".Contains(c)) { tokens.Add(new Token(TokenType.Punctuation, c.ToString())); pos++; continue; }

                throw new Exception($"Неизвестный символ: '{c}' (код {(int)c})");
            }
            tokens.Add(new Token(TokenType.EOF, ""));
            return tokens;
        }
    }

    // === 3. АБСТРАКТНОЕ СИНТАКСИЧЕСКОЕ ДЕРЕВО (AST) ===
    public abstract class AstNode { }
    public abstract class Expr : AstNode { }
    public abstract class Stmt : AstNode { }

    public class NumberExpr : Expr { public int Value; }
    public class StringExpr : Expr { public string Value; }
    public class BoolExpr : Expr { public bool Value; }
    public class IdentifierExpr : Expr { public string Name; }
    public class BinaryExpr : Expr { public string Op; public Expr Left, Right; }
    public class CallExpr : Expr { public string Name; public List<Expr> Args; }

    public class VarDeclStmt : Stmt { public string Name; public Expr Value; }
    public class AssignStmt : Stmt { public string Name; public Expr Value; }
    public class BlockStmt : Stmt { public List<Stmt> Statements = new(); }
    public class IfStmt : Stmt { public Expr Condition; public BlockStmt TrueBlock; public BlockStmt FalseBlock; }
    public class WhileStmt : Stmt { public Expr Condition; public BlockStmt Body; }
    public class FunctionStmt : Stmt { public string Name; public List<string> Args; public BlockStmt Body; }
    public class ReturnStmt : Stmt { public Expr Value; }
    public class PrintStmt : Stmt { public Expr Value; }

    // === 4. ПАРСЕР (Грамматика) ===
    public class Parser
    {
        private List<Token> tokens;
        private int pos = 0;

        public Parser(List<Token> tokens) { this.tokens = tokens; }

        private Token Current => pos < tokens.Count ? tokens[pos] : tokens[^1];
        private Token Consume(string expectedValue = null)
        {
            if (expectedValue != null && Current.Value != expectedValue)
                throw new Exception($"Ожидалось '{expectedValue}', получено '{Current.Value}'");
            return tokens[pos++];
        }

        public List<Stmt> ParseProgram()
        {
            var stmts = new List<Stmt>();
            while (Current.Type != TokenType.EOF) stmts.Add(ParseStatement());
            return stmts;
        }

        private Stmt ParseStatement()
        {
            if (Current.Value == "var")
            {
                Consume("var");
                var name = Consume().Value;
                Consume("=");
                var val = ParseExpr();
                return new VarDeclStmt { Name = name, Value = val };
            }
            if (Current.Value == "fn")
            {
                Consume("fn");
                var name = Consume().Value;
                Consume("(");
                var args = new List<string>();
                while (Current.Value != ")")
                {
                    args.Add(Consume().Value);
                    if (Current.Value == ",") Consume(",");
                }
                Consume(")");
                var body = ParseBlock();
                return new FunctionStmt { Name = name, Args = args, Body = body };
            }
            if (Current.Value == "if")
            {
                Consume("if");
                Consume("(");
                var cond = ParseExpr();
                Consume(")");
                var tBlock = ParseBlock();
                BlockStmt fBlock = null;
                if (Current.Value == "else") { Consume("else"); fBlock = ParseBlock(); }
                return new IfStmt { Condition = cond, TrueBlock = tBlock, FalseBlock = fBlock };
            }
            if (Current.Value == "while")
            {
                Consume("while");
                Consume("(");
                var cond = ParseExpr();
                Consume(")");
                var body = ParseBlock();
                return new WhileStmt { Condition = cond, Body = body };
            }
            if (Current.Value == "return") { Consume("return"); return new ReturnStmt { Value = ParseExpr() }; }
            if (Current.Value == "print") { Consume("print"); return new PrintStmt { Value = ParseExpr() }; }

            // Присваивание: identifier = expr
            var idToken = Consume();
            Consume("=");
            return new AssignStmt { Name = idToken.Value, Value = ParseExpr() };
        }

        private BlockStmt ParseBlock()
        {
            Consume("{");
            var block = new BlockStmt();
            while (Current.Value != "}") block.Statements.Add(ParseStatement());
            Consume("}");
            return block;
        }

        private Expr ParseExpr() => ParseEquality();

        private Expr ParseEquality()
        {
            var left = ParseRelational();
            while (Current.Value == "==" || Current.Value == "!=")
            {
                string op = Consume().Value;
                left = new BinaryExpr { Left = left, Op = op, Right = ParseRelational() };
            }
            return left;
        }

        private Expr ParseRelational()
        {
            var left = ParseAdditive();
            while (Current.Value == "<" || Current.Value == "<=" || Current.Value == ">" || Current.Value == ">=")
            {
                string op = Consume().Value;
                left = new BinaryExpr { Left = left, Op = op, Right = ParseAdditive() };
            }
            return left;
        }

        private Expr ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (Current.Value == "+" || Current.Value == "-")
            {
                string op = Consume().Value;
                left = new BinaryExpr { Left = left, Op = op, Right = ParseMultiplicative() };
            }
            return left;
        }

        private Expr ParseMultiplicative()
        {
            var left = ParseFactor();
            while (Current.Value == "*" || Current.Value == "/")
            {
                string op = Consume().Value;
                left = new BinaryExpr { Left = left, Op = op, Right = ParseFactor() };
            }
            return left;
        }

        private Expr ParseFactor()
        {
            var token = Consume();
            if (token.Type == TokenType.Number) return new NumberExpr { Value = int.Parse(token.Value) };
            if (token.Type == TokenType.String) return new StringExpr { Value = token.Value };
            if (token.Value == "true" || token.Value == "false") return new BoolExpr { Value = token.Value == "true" };

            if (token.Type == TokenType.Identifier || token.Value == "input")
            {
                if (Current.Value == "(") // Вызов функции
                {
                    Consume("(");
                    var args = new List<Expr>();
                    while (Current.Value != ")") { args.Add(ParseExpr()); if (Current.Value == ",") Consume(","); }
                    Consume(")");
                    return new CallExpr { Name = token.Value, Args = args };
                }
                return new IdentifierExpr { Name = token.Value };
            }
            throw new Exception($"Неожиданный токен в выражении: '{token.Value}'");
        }
    }

    // === 5. ИНТЕРПРЕТАТОР ===
    public class LanguageInterpreter
    {
        // События для связи с UI
        public event Action<string, object> OnVariableAssigned;
        public event Action<List<string>> OnCallStackChanged;
        public event Action<string> OnOutput;
        public Func<string, Task<string>> RequestInputAsync;

        // Окружения и функции
        private Dictionary<string, object> globalEnv = new();
        private Dictionary<string, FunctionStmt> functions = new();
        private Stack<string> callStack = new();

        public async Task RunAsync(string code)
        {
            try
            {
                var tokens = new Lexer(code).Tokenize();
                var stmts = new Parser(tokens).ParseProgram();

                // Первый проход: регистрируем все функции
                foreach (var stmt in stmts)
                    if (stmt is FunctionStmt fn)
                        functions[fn.Name] = fn;

                // Второй проход: выполняем
                foreach (var stmt in stmts)
                    if (stmt is not FunctionStmt)
                        await ExecStmt(stmt, globalEnv);

                OnOutput?.Invoke("\n--- Выполнение завершено ---");
            }
            catch (Exception ex)
            {
                OnOutput?.Invoke($"\n[ОШИБКА] {ex.Message}");
            }
        }

        // Собирает список объявленных функций для инспектора
        public static List<string> ExtractFunctions(string code)
        {
            var result = new List<string>();
            try
            {
                var tokens = new Lexer(code).Tokenize();
                var stmts = new Parser(tokens).ParseProgram();
                foreach (var stmt in stmts)
                    if (stmt is FunctionStmt fn)
                        result.Add($"fn {fn.Name}({string.Join(", ", fn.Args)})");
            }
            catch { /* игнорируем ошибки при неполном коде */ }
            return result;
        }

        private async Task ExecStmt(Stmt stmt, Dictionary<string, object> env)
        {
            switch (stmt)
            {
                case VarDeclStmt vd:
                    var vdVal = await EvalExpr(vd.Value, env);
                    env[vd.Name] = vdVal;
                    OnVariableAssigned?.Invoke(vd.Name, vdVal);
                    break;

                case AssignStmt asgn:
                    var asgnVal = await EvalExpr(asgn.Value, env);
                    if (env.ContainsKey(asgn.Name))
                    {
                        env[asgn.Name] = asgnVal;
                        OnVariableAssigned?.Invoke(asgn.Name, asgnVal);
                    }
                    else if (globalEnv.ContainsKey(asgn.Name))
                    {
                        globalEnv[asgn.Name] = asgnVal;
                        OnVariableAssigned?.Invoke(asgn.Name, asgnVal);
                    }
                    else
                        throw new Exception($"Переменная '{asgn.Name}' не объявлена. Используйте 'var'.");
                    break;

                case PrintStmt ps:
                    var pVal = await EvalExpr(ps.Value, env);
                    OnOutput?.Invoke(pVal?.ToString() ?? "null");
                    break;

                case IfStmt ifs:
                    var cond = await EvalExpr(ifs.Condition, env);
                    if (IsTruthy(cond))
                        await ExecBlock(ifs.TrueBlock, env);
                    else if (ifs.FalseBlock != null)
                        await ExecBlock(ifs.FalseBlock, env);
                    break;

                case WhileStmt ws:
                    int iterLimit = 100_000;
                    while (IsTruthy(await EvalExpr(ws.Condition, env)))
                    {
                        await ExecBlock(ws.Body, env);
                        if (--iterLimit <= 0) throw new Exception("Превышен лимит итераций цикла (возможен бесконечный цикл).");
                    }
                    break;

                case ReturnStmt rs:
                    var retVal = await EvalExpr(rs.Value, env);
                    throw new ReturnException(retVal);

                case BlockStmt blk:
                    await ExecBlock(blk, env);
                    break;

                case FunctionStmt:
                    // уже зарегистрирована, пропускаем
                    break;

                default:
                    throw new Exception($"Неизвестный оператор: {stmt.GetType().Name}");
            }
        }

        private async Task ExecBlock(BlockStmt block, Dictionary<string, object> parentEnv)
        {
            // Создаём новое локальное окружение, наследующее родительское
            var localEnv = new Dictionary<string, object>(parentEnv);
            foreach (var stmt in block.Statements)
                await ExecStmt(stmt, localEnv);
            // Записываем обратно изменения переменных из родительского окружения
            foreach (var key in parentEnv.Keys)
                if (localEnv.ContainsKey(key))
                    parentEnv[key] = localEnv[key];
        }

        private async Task<object> EvalExpr(Expr expr, Dictionary<string, object> env)
        {
            switch (expr)
            {
                case NumberExpr n: return n.Value;
                case StringExpr s: return s.Value;
                case BoolExpr b: return b.Value;

                case IdentifierExpr id:
                    if (env.TryGetValue(id.Name, out var v)) return v;
                    if (globalEnv.TryGetValue(id.Name, out var gv)) return gv;
                    throw new Exception($"Переменная '{id.Name}' не определена.");

                case BinaryExpr bin:
                    var left = await EvalExpr(bin.Left, env);
                    var right = await EvalExpr(bin.Right, env);
                    return EvalBinary(bin.Op, left, right);

                case CallExpr call:
                    return await EvalCall(call, env);

                default:
                    throw new Exception($"Неизвестное выражение: {expr.GetType().Name}");
            }
        }

        private object EvalBinary(string op, object left, object right)
        {
            // Конкатенация строк через +
            if (op == "+" && (left is string || right is string))
                return left?.ToString() + right?.ToString();

            // Арифметика
            if (left is int li && right is int ri)
            {
                return op switch
                {
                    "+" => li + ri,
                    "-" => li - ri,
                    "*" => li * ri,
                    "/" => ri == 0 ? throw new Exception("Деление на ноль.") : (object)(li / ri),
                    "==" => li == ri,
                    "!=" => li != ri,
                    "<" => li < ri,
                    "<=" => li <= ri,
                    ">" => li > ri,
                    ">=" => li >= ri,
                    _ => throw new Exception($"Неизвестный оператор: {op}")
                };
            }

            // Сравнение bool
            if (left is bool lb && right is bool rb)
            {
                return op switch
                {
                    "==" => lb == rb,
                    "!=" => lb != rb,
                    _ => throw new Exception($"Оператор '{op}' не применим к bool.")
                };
            }

            // Сравнение строк
            if (left is string ls && right is string rs)
            {
                return op switch
                {
                    "==" => ls == rs,
                    "!=" => ls != rs,
                    _ => throw new Exception($"Оператор '{op}' не применим к строкам.")
                };
            }

            throw new Exception($"Несовместимые типы для оператора '{op}': {left?.GetType().Name} и {right?.GetType().Name}");
        }

        private async Task<object> EvalCall(CallExpr call, Dictionary<string, object> env)
        {
            // Встроенная функция input()
            if (call.Name == "input")
            {
                string prompt = call.Args.Count > 0
                    ? (await EvalExpr(call.Args[0], env))?.ToString() ?? ""
                    : "";

                if (RequestInputAsync == null)
                    throw new Exception("Функция input() недоступна в этом контексте.");

                string raw = await RequestInputAsync(prompt);
                // Пытаемся распознать как число
                if (int.TryParse(raw, out int num)) return num;
                return raw;
            }

            // Пользовательская функция
            if (!functions.TryGetValue(call.Name, out var fn))
                throw new Exception($"Функция '{call.Name}' не определена.");

            if (call.Args.Count != fn.Args.Count)
                throw new Exception($"Функция '{call.Name}': ожидается {fn.Args.Count} аргументов, передано {call.Args.Count}.");

            // Вычисляем аргументы
            var localEnv = new Dictionary<string, object>(globalEnv);
            for (int i = 0; i < fn.Args.Count; i++)
                localEnv[fn.Args[i]] = await EvalExpr(call.Args[i], env);

            // Обновляем стек вызовов
            callStack.Push($"{call.Name}({string.Join(", ", fn.Args)})");
            OnCallStackChanged?.Invoke(new List<string>(callStack));

            try
            {
                await ExecBlock(fn.Body, localEnv);
                return null;
            }
            catch (ReturnException ret)
            {
                return ret.Value;
            }
            finally
            {
                callStack.Pop();
                OnCallStackChanged?.Invoke(new List<string>(callStack));
            }
        }

        private bool IsTruthy(object value) => value switch
        {
            bool b => b,
            int i => i != 0,
            string s => !string.IsNullOrEmpty(s),
            null => false,
            _ => true
        };
    }
}
