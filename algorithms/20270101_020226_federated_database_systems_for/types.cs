using System;
using System.Collections.Generic;

namespace FederatedDemo
{
    // Represents a single row in a table as a mapping from column name to value.
    public sealed class Row
    {
        private readonly Dictionary<string, object> _values;

        public Row(Dictionary<string, object> values)
        {
            _values = values ?? throw new ArgumentNullException(nameof(values));
        }

        // Indexer for column access.
        public object this[string column]
        {
            get
            {
                if (column == null) throw new ArgumentNullException(nameof(column));
                if (!_values.TryGetValue(column, out var value))
                    throw new KeyNotFoundException($"Column '{column}' does not exist in the row.");
                return value;
            }
        }

        // Returns a shallow copy containing only the requested columns.
        public Row Project(IEnumerable<string> columns)
        {
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            var projected = new Dictionary<string, object>();
            foreach (var col in columns)
            {
                projected[col] = this[col]; // will throw if column missing
            }
            return new Row(projected);
        }

        // Exposes the underlying dictionary for read‑only enumeration.
        public IReadOnlyDictionary<string, object> Values => _values;
    }

    // Represents a table: a collection of rows.
    public sealed class Table
    {
        private readonly List<Row> _rows = new List<Row>();

        public string Name { get; }

        public Table(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        public void Insert(Row row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            _rows.Add(row);
        }

        public IReadOnlyList<Row> Rows => _rows;
    }

    // Represents a logical database containing multiple tables.
    public sealed class Database
    {
        private readonly Dictionary<string, Table> _tables = new Dictionary<string, Table>(StringComparer.OrdinalIgnoreCase);

        public string Name { get; }

        public Database(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        public void AddTable(Table table)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            if (_tables.ContainsKey(table.Name))
                throw new InvalidOperationException($"Table '{table.Name}' already exists in database '{Name}'.");
            _tables[table.Name] = table;
        }

        public Table GetTable(string tableName)
        {
            if (tableName == null) throw new ArgumentNullException(nameof(tableName));
            if (!_tables.TryGetValue(tableName, out var table))
                throw new KeyNotFoundException($"Table '{tableName}' not found in database '{Name}'.");
            return table;
        }

        public bool ContainsTable(string tableName) => _tables.ContainsKey(tableName);
    }

    // Simple query descriptor used by the engine.
    public sealed class Query
    {
        public string DatabaseName { get; }
        public string TableName { get; }
        public IReadOnlyList<string> Columns { get; } // null or empty => all columns
        public Func<Row, bool> Predicate { get; } // null => no filter

        public Query(string databaseName, string tableName,
                     IReadOnlyList<string> columns = null,
                     Func<Row, bool> predicate = null)
        {
            DatabaseName = databaseName ?? throw new ArgumentNullException(nameof(databaseName));
            TableName = tableName ?? throw new ArgumentNullException(nameof(tableName));
            Columns = columns; // may be null
            Predicate = predicate; // may be null
        }
    }
}
