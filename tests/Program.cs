using System;
using System.Collections.Generic;
using System.Linq;
using DatabaseDetective.Autocomplete;

// "|" marks the caret. Expected names are listed in order; "" means the list stays closed.
var tables = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
{
    ["cops"] = new[] { "badge_number", "first_name", "last_name", "security_level" },
    ["timesheet"] = new[] { "badge_number", "checkin_time", "checkout_time" },
    ["suspects"] = new[] { "suspect_number", "first_name", "occupation" },
};

var cases = new (string Query, string Expected)[]
{
    ("s|", ""),
    ("SELECT f|", "first_name"),
    ("SELECT F|", "first_name"),
    ("SELECT s|", "security_level suspect_number suspects"),
    ("SELECT name|", "first_name last_name"),
    ("SELECT |", ""),
    ("SELECT * f|", ""),
    ("SELECT * FROM |", ""),
    ("SELECT * FROM c|", "cops"),
    ("SELECT * FROM cops, t|", "timesheet"),
    ("SELECT * FROM cops c|", ""),
    ("SELECT * FROM cops JOIN t|", "timesheet"),
    ("SELECT * FROM cops WHERE s|", "security_level"),
    ("SELECT c| FROM cops", "cops"),
    ("SELECT c| FROM timesheet", "checkin_time checkout_time"),
    ("SELECT b| FROM cops JOIN timesheet ON 1", "badge_number"),
    ("SELECT c.| FROM cops c", "badge_number first_name last_name security_level"),
    ("SELECT t.ch| FROM cops AS c JOIN timesheet AS t", "checkin_time checkout_time"),
    ("SELECT cops.l|", "last_name"),
    ("SELECT x.l|", ""),
    ("SELECT * FROM cops c JOIN timesheet t ON c.b|", "badge_number"),
    ("SELECT * FROM cops WHERE first_name = 'l|", ""),
    ("SELECT * FROM cops -- l|", ""),
    ("SELECT * FROM cops /* l */ WHERE l|", "last_name"),
    ("SELECT first_name f|", ""),
    ("SELECT first_name AS f|", ""),
    ("SELECT * FROM cops WHERE first_name = 'a' l|", ""),
    ("SELECT * FROM cops GROUP b|", ""),
    ("SELECT * FROM cops GROUP BY l|", "last_name"),
    ("SELECT * FROM cops ORDER BY first_name, l|", "last_name"),
    ("SELECT COUNT(b|", "badge_number"),
    ("SELECT * FROM cops WHERE badge_number IN (SELECT b| FROM timesheet)", "badge_number"),
    ("SELECT 2 * s|", "security_level suspect_number suspects"),
    ("SELECT fi|rst_name FROM cops", ""),
    ("SELECT first_name| FROM cops", ""),
    ("SELECT on|", ""),
    ("SELECT * FROM cops WHERE badge_number = 1|", ""),
    ("SELECT * FROM\ncops\nWHERE\n\tl|", "last_name"),
};

int failed = 0;
foreach (var (query, expected) in cases)
{
    int caret = query.IndexOf('|');
    string actual = string.Join(" ", SuggestionEngine.Suggest(query.Remove(caret, 1), caret, tables).Items.Select(i => i.Text));
    if (actual == expected) continue;
    failed++;
    Console.WriteLine($"FAIL {query}\n  expected: {expected}\n  actual:   {actual}");
}
Console.WriteLine($"{cases.Length - failed}/{cases.Length} passed");
return failed == 0 ? 0 : 1;
