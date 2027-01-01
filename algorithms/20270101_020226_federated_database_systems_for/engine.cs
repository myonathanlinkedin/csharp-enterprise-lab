using System;
using System.Collections.Generic;
using System.Linq;

namespace FederatedDemo
{
    // Core federated engine that manages multiple autonomous databases.
    public sealed class FederatedEngine
    {
        private readonly Dictionary<string, Database> _databases = new Dictionary<string, Database>(StringComparer.OrdinalIgnoreCase);

        // Registers a new autonomous database.
        public void RegisterDatabase(Database db)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (_databases.ContainsKey(db.Name))
                throw new InvalidOperationException($"Database '{db.Name}' is already registered.");
            _databases[db.Name] = db;
        }

        // Retrieves a registered database; throws if not found.
        public Database GetDatabase(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (!_databases.TryGetValue(name, out var db))
                throw new KeyNotFoundException($"Database '{name}' is not registered.");
            return db;
        }

        // Executes a query against the federated system.
        public List<Row> ExecuteQuery(Query query)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));

            var db = GetDatabase(query.DatabaseName);
            var table = db.GetTable(query.TableName);

            IEnumerable<Row> source = table.Rows;

            // Apply predicate if supplied.
            if (query.Predicate != null)
                source = source.Where(query.Predicate);

            // Projection.
            if (query.Columns != null && query.Columns.Count > 0)
                source = source.Select(r => r.Project(query.Columns));
            // else keep full rows.

            // Materialize result.
            return source.ToList();
        }
    }
}
