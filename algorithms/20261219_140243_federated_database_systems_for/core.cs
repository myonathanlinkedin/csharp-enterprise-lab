using System;
using System.Collections.Generic;
using System.Linq;

namespace FederatedDB
{
    // Represents a single row in a table.
    public sealed class Row
    {
        private readonly Dictionary<string, object> _fields;

        public Row(Dictionary<string, object> fields)
        {
            _fields = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in fields)
                _fields[kvp.Key] = kvp.Value;
        }

        public object this[string column]
        {
            get
            {
                if (!_fields.TryGetValue(column, out var value))
                    throw new InvalidOperationException($"Column '{column}' does not exist in the row.");
                return value;
            }
        }

        public bool ContainsColumn(string column) => _fields.ContainsKey(column);

        public IReadOnlyDictionary<string, object> Fields => _fields;
    }

    // In‑memory table storing rows.
    public sealed class Table
    {
        private readonly List<Row> _rows = new();

        public string Name { get; }

        public Table(string name) => Name = name ?? throw new ArgumentNullException(nameof(name));

        public void AddRow(Dictionary<string, object> fields) => _rows.Add(new Row(fields));

        public IEnumerable<Row> Rows => _rows;
    }

    // In‑memory autonomous database.
    public sealed class Database
    {
        private readonly Dictionary<string, Table> _tables = new(StringComparer.OrdinalIgnoreCase);

        public string Name { get; }

        public Database(string name) => Name = name ?? throw new ArgumentNullException(nameof(name));

        public void AddTable(Table table)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            _tables[table.Name] = table;
        }

        public bool TryGetTable(string name, out Table table) => _tables.TryGetValue(name, out table);
    }

    // Simple representation of a SELECT query.
    internal sealed class Query
    {
        public List<string> Columns { get; } = new();
        public string TableName { get; set; } = string.Empty;
        public bool HasPredicate { get; set; }
        public string PredicateColumn { get; set; } = string.Empty;
        public string PredicateValue { get; set; } = string.Empty;
    }

    // Very small parser for a subset of SQL.
    internal static class SimpleQueryParser
    {
        public static Query Parse(string sql)
        {
            if (string.IsNullOrWhiteSpace(sql))
                throw new ArgumentException("SQL query cannot be empty.", nameof(sql));

            var tokens = Tokenize(sql);
            var query = new Query();

            // Expect SELECT
            Expect(tokens, "SELECT");
            // Columns list
            var cols = new List<string>();
            while (true)
            {
                var token = tokens.Dequeue();
                if (token == "*")
                {
                    cols.Add("*");
                    break;
                }
                cols.Add(token.TrimEnd(','));
                if (!token.EndsWith(",")) break;
            }
            query.Columns.AddRange(cols);

            // FROM
            Expect(tokens, "FROM");
            query.TableName = tokens.Dequeue();

            // Optional WHERE
            if (tokens.Count > 0)
            {
                Expect(tokens, "WHERE");
                query.PredicateColumn = tokens.Dequeue();
                Expect(tokens, "=");
                query.PredicateValue = tokens.Dequeue().Trim('\'');
                query.HasPredicate = true;
            }

            return query;
        }

        private static Queue<string> Tokenize(string sql)
        {
            var parts = new List<string>();
            var current = "";
            bool inString = false;
            foreach (var ch in sql)
            {
                if (ch == '\'' && !inString)
                {
                    inString = true;
                    current += ch;
                }
                else if (ch == '\'' && inString)
                {
                    inString = false;
                    current += ch;
                    parts.Add(current);
                    current = "";
                }
                else if (char.IsWhiteSpace(ch) && !inString)
                {
                    if (current.Length > 0)
                    {
                        parts.Add(current);
                        current = "";
                    }
                }
                else if (ch == ',' && !inString)
                {
                    if (current.Length > 0)
                    {
                        parts.Add(current + ",");
                        current = "";
                    }
                }
                else if (ch == '=' && !inString)
                {
                    if (current.Length > 0)
                    {
                        parts.Add(current);
                        current = "";
                    }
                    parts.Add("=");
                }
                else
                {
                    current += ch;
                }
            }
            if (current.Length > 0) parts.Add(current);
            return new Queue<string>(parts.Select(p => p.Trim()));
        }

        private static void Expect(Queue<string> tokens, string expected)
        {
            if (tokens.Count == 0)
                throw new InvalidOperationException($"Expected token '{expected}' but reached end of query.");
            var token = tokens.Dequeue();
            if (!string.Equals(token, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Expected token '{expected}' but found '{token}'.");
        }
    }

    // Core federated engine.
    public sealed class FederatedEngine
    {
        private readonly List<Database> _databases = new();

        public void RegisterDatabase(Database db)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            _databases.Add(db);
        }

        // Returns list of projected rows as dictionaries.
        public List<Dictionary<string, object>> ExecuteQuery(string sql)
        {
            var query = SimpleQueryParser.Parse(sql);
            var result = new List<Dictionary<string, object>>();

            // Locate tables across all databases.
            var matchingTables = new List<Table>();
            foreach (var db in _databases)
            {
                if (db.TryGetTable(query.TableName, out var tbl))
                    matchingTables.Add(tbl);
            }

            if (matchingTables.Count == 0)
                throw new InvalidOperationException($"Table '{query.TableName}' not found in any registered database.");

            foreach (var table in matchingTables)
            {
                foreach (var row in table.Rows)
                {
                    if (query.HasPredicate)
                    {
                        if (!row.ContainsColumn(query.PredicateColumn))
                            throw new InvalidOperationException($"Predicate column '{query.PredicateColumn}' does not exist in table '{table.Name}'.");
                        var cell = row[query.PredicateColumn]?.ToString();
                        if (!string.Equals(cell, query.PredicateValue, StringComparison.Ordinal))
                            continue;
                    }

                    var projected = ProjectRow(row, query.Columns);
                    result.Add(projected);
                }
            }

            return result;
        }

        private static Dictionary<string, object> ProjectRow(Row row, List<string> columns)
        {
            var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (columns.Count == 1 && columns[0] == "*")
            {
                foreach (var kvp in row.Fields)
                    dict[kvp.Key] = kvp.Value;
                return dict;
            }

            foreach (var col in columns)
            {
                var cleanCol = col.TrimEnd(',');
                if (!row.ContainsColumn(cleanCol))
                    throw new InvalidOperationException($"Requested column '{cleanCol}' does not exist in the row.");
                dict[cleanCol] = row[cleanCol];
            }
            return dict;
        }
    }
}
