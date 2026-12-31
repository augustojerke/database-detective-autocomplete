using System;
using System.Collections.Generic;
using System.Linq;

namespace DatabaseDetective.Autocomplete
{
    public enum SuggestionKind { Table, Column }

    public sealed class Suggestion
    {
        public string Text;
        public string Detail;
        public SuggestionKind Kind;
    }

    public sealed class SuggestionResult
    {
        public static readonly SuggestionResult None = new SuggestionResult();

        /// <summary>Index in the query where the word being completed starts.</summary>
        public int WordStart;
        public string Word = "";
        public List<Suggestion> Items = new List<Suggestion>();
    }

    /// <summary>
    /// Decides what to suggest for a query and caret position. It has no Unity
    /// dependency, so it can be tested outside the game.
    /// </summary>
    public static class SuggestionEngine
    {
        private enum TokenType { Word, Literal, Symbol }

        private struct Token
        {
            public TokenType Type;
            public string Text;
        }

        private static HashSet<string> Set(string words) =>
            new HashSet<string>(words.Split(' '), StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> Keywords = Set(
            "SELECT DISTINCT ALL FROM WHERE GROUP ORDER BY HAVING LIMIT OFFSET AS ON USING " +
            "JOIN INNER LEFT RIGHT FULL OUTER CROSS NATURAL UNION INTERSECT EXCEPT " +
            "AND OR NOT IN IS NULL LIKE GLOB BETWEEN EXISTS CASE WHEN THEN ELSE END " +
            "ASC DESC WITH VALUES");

        // After these the player types a new name or another keyword, never a table or column.
        private static readonly HashSet<string> NothingAfter = Set(
            "AS GROUP ORDER INNER LEFT RIGHT FULL OUTER CROSS NATURAL IS NULL END ASC DESC " +
            "LIMIT OFFSET UNION INTERSECT EXCEPT WITH VALUES");

        private static readonly HashSet<string> Clauses = Set(
            "SELECT FROM JOIN WHERE ON USING GROUP ORDER HAVING LIMIT");

        public static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

        public static SuggestionResult Suggest(
            string query, int caret, IDictionary<string, string[]> tables, int minChars = 1)
        {
            if (string.IsNullOrEmpty(query) || tables == null || tables.Count == 0) return SuggestionResult.None;
            if (caret < 0 || caret > query.Length) return SuggestionResult.None;
            // Editing the middle of an existing word: stay out of the way.
            if (caret < query.Length && IsWordChar(query[caret])) return SuggestionResult.None;

            int start = caret;
            while (start > 0 && IsWordChar(query[start - 1])) start--;
            string word = query.Substring(start, caret - start);
            if (word.Length > 0 && char.IsDigit(word[0])) return SuggestionResult.None;
            if (Keywords.Contains(word)) return SuggestionResult.None;

            if (!Tokenize(query.Substring(0, start), out List<Token> before)) return SuggestionResult.None;
            Tokenize(query.Substring(caret), out List<Token> after);
            Dictionary<string, string> scope = FindTablesInUse(before, after, tables);

            var found = new List<Suggestion>();

            if (before.Count >= 2 && IsSymbol(before[before.Count - 1], ".") &&
                before[before.Count - 2].Type == TokenType.Word)
            {
                string owner = before[before.Count - 2].Text;
                if (!scope.TryGetValue(owner, out string table)) table = FindTable(tables, owner);
                if (table == null) return SuggestionResult.None;
                AddColumns(found, tables, new[] { table });
            }
            else
            {
                if (word.Length < Math.Max(1, minChars) || !ExpectsName(before)) return SuggestionResult.None;

                if (ExpectsTable(before))
                {
                    AddTables(found, tables.Keys);
                }
                else
                {
                    List<string> inUse = scope.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    AddColumns(found, tables, inUse.Count > 0 ? inUse : tables.Keys.ToList());
                    AddTables(found, inUse.Count > 0 ? inUse : tables.Keys.ToList());
                }
            }

            List<Suggestion> items = Filter(found, word);
            // Nothing left to complete.
            if (items.Count == 1 && items[0].Text.Equals(word, StringComparison.OrdinalIgnoreCase))
                return SuggestionResult.None;
            return new SuggestionResult { WordStart = start, Word = word, Items = items };
        }

        private static List<Suggestion> Filter(List<Suggestion> all, string word)
        {
            if (word.Length == 0) return all;
            IEnumerable<Suggestion> starts = all.Where(
                s => s.Text.StartsWith(word, StringComparison.OrdinalIgnoreCase));
            // "name" should also find "first_name", but one letter would match almost everything.
            IEnumerable<Suggestion> contains = word.Length < 2
                ? Enumerable.Empty<Suggestion>()
                : all.Where(s => s.Text.IndexOf(word, StringComparison.OrdinalIgnoreCase) > 0);
            return starts.Concat(contains.Where(
                s => !s.Text.StartsWith(word, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        private static void AddTables(List<Suggestion> list, IEnumerable<string> names)
        {
            foreach (string name in names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                list.Add(new Suggestion { Text = name, Detail = "table", Kind = SuggestionKind.Table });
        }

        private static void AddColumns(
            List<Suggestion> list, IDictionary<string, string[]> tables, ICollection<string> owners)
        {
            var byColumn = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (string owner in owners)
            {
                foreach (string column in tables[owner] ?? new string[0])
                {
                    if (string.IsNullOrEmpty(column)) continue;
                    if (!byColumn.TryGetValue(column, out List<string> users))
                    {
                        byColumn[column] = users = new List<string>();
                        order.Add(column);
                    }
                    users.Add(owner);
                }
            }
            foreach (string column in order)
            {
                List<string> users = byColumn[column];
                string detail = string.Join(", ", users.Take(2)) + (users.Count > 2 ? ", ..." : "");
                list.Add(new Suggestion { Text = column, Detail = detail, Kind = SuggestionKind.Column });
            }
        }

        private static bool ExpectsName(List<Token> before)
        {
            if (before.Count == 0) return false;
            Token last = before[before.Count - 1];
            if (last.Type == TokenType.Literal) return false;
            if (last.Type == TokenType.Word) return Keywords.Contains(last.Text) && !NothingAfter.Contains(last.Text);
            if (last.Text == ")" || last.Text == "." || last.Text == ";") return false;
            if (last.Text == "*" && before.Count >= 2)
            {
                // "SELECT * f" is about to become FROM; "price * f" is a multiplication.
                Token previous = before[before.Count - 2];
                bool isWildcard = IsSymbol(previous, ".") || IsSymbol(previous, ",") ||
                                  (previous.Type == TokenType.Word && Keywords.Contains(previous.Text));
                return !isWildcard;
            }
            return true;
        }

        private static bool ExpectsTable(List<Token> before)
        {
            int depth = 0;
            for (int i = before.Count - 1; i >= 0; i--)
            {
                if (IsSymbol(before[i], ")")) depth++;
                else if (IsSymbol(before[i], "(")) { if (depth > 0) depth--; }
                else if (depth == 0 && before[i].Type == TokenType.Word && Clauses.Contains(before[i].Text))
                    return Is(before[i], "FROM") || Is(before[i], "JOIN");
            }
            return false;
        }

        /// <summary>Maps every table name and alias used in FROM/JOIN to the real table.</summary>
        private static Dictionary<string, string> FindTablesInUse(
            List<Token> before, List<Token> after, IDictionary<string, string[]> tables)
        {
            var scope = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (List<Token> tokens in new[] { before, after })
            {
                bool inFrom = tokens == after && ExpectsTable(before);
                for (int i = 0; i < tokens.Count; i++)
                {
                    if (tokens[i].Type != TokenType.Word) continue;
                    if (Clauses.Contains(tokens[i].Text))
                    {
                        inFrom = Is(tokens[i], "FROM") || Is(tokens[i], "JOIN");
                        continue;
                    }
                    if (!inFrom) continue;
                    string table = FindTable(tables, tokens[i].Text);
                    if (table == null) continue;
                    scope[table] = table;

                    int next = i + 1;
                    if (next < tokens.Count && Is(tokens[next], "AS")) next++;
                    if (next < tokens.Count && tokens[next].Type == TokenType.Word &&
                        !Keywords.Contains(tokens[next].Text))
                    {
                        scope[tokens[next].Text] = table;
                        i = next;
                    }
                }
            }
            return scope;
        }

        private static string FindTable(IDictionary<string, string[]> tables, string name) =>
            tables.Keys.FirstOrDefault(t => t.Equals(name, StringComparison.OrdinalIgnoreCase));

        private static bool Is(Token token, string word) =>
            token.Type == TokenType.Word && token.Text.Equals(word, StringComparison.OrdinalIgnoreCase);

        private static bool IsSymbol(Token token, string symbol) =>
            token.Type == TokenType.Symbol && token.Text == symbol;

        /// <summary>Returns false when the text ends inside a string or a comment.</summary>
        private static bool Tokenize(string text, out List<Token> tokens)
        {
            tokens = new List<Token>();
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '\'' || c == '"')
                {
                    int end = text.IndexOf(c, i + 1);
                    if (end < 0) return false;
                    tokens.Add(new Token { Type = TokenType.Literal, Text = text.Substring(i, end - i + 1) });
                    i = end + 1;
                    continue;
                }
                if (c == '-' && i + 1 < text.Length && text[i + 1] == '-')
                {
                    int end = text.IndexOf('\n', i);
                    if (end < 0) return false;
                    i = end + 1;
                    continue;
                }
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (end < 0) return false;
                    i = end + 2;
                    continue;
                }
                if (IsWordChar(c))
                {
                    int start = i;
                    while (i < text.Length && IsWordChar(text[i])) i++;
                    tokens.Add(new Token
                    {
                        Type = char.IsDigit(c) ? TokenType.Literal : TokenType.Word,
                        Text = text.Substring(start, i - start)
                    });
                    continue;
                }
                tokens.Add(new Token { Type = TokenType.Symbol, Text = c.ToString() });
                i++;
            }
            return true;
        }
    }
}
