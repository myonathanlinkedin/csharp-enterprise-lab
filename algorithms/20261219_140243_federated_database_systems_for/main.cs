using System;
using System.Collections.Generic;
using FederatedDB;

namespace FederatedDBTest
{
    internal static class Assert
    {
        public static void AreEqual<T>(T expected, T actual, string message = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException($"Assert.AreEqual failed. Expected: {expected}, Actual: {actual}. {message}");
        }

        public static void IsTrue(bool condition, string message = "")
        {
            if (!condition)
                throw new InvalidOperationException($"Assert.IsTrue failed. {message}");
        }

        public static void Fail(string message) => throw new InvalidOperationException($"Assert.Fail: {message}");
    }

    internal static class Program
    {
        static void Main()
        {
            // Build first autonomous database.
            var db1 = new Database("DB1");
            var tblCustomers = new Table("Customers");
            tblCustomers.AddRow(new Dictionary<string, object> { { "Id", 1 }, { "Name", "Alice" }, { "Country", "US" } });
            tblCustomers.AddRow(new Dictionary<string, object> { { "Id", 2 }, { "Name", "Bob" }, { "Country", "CA" } });
            db1.AddTable(tblCustomers);

            // Build second autonomous database with same schema.
            var db2 = new Database("DB2");
            var tblCustomers2 = new Table("Customers");
            tblCustomers2.AddRow(new Dictionary<string, object> { { "Id", 3 }, { "Name", "Carlos" }, { "Country", "MX" } });
            db2.AddTable(tblCustomers2);

            // Build third database with a different table.
            var db3 = new Database("DB3");
            var tblOrders = new Table("Orders");
            tblOrders.AddRow(new Dictionary<string, object> { { "OrderId", 100 }, { "CustomerId", 1 }, { "Amount", 250.0 } });
            db3.AddTable(tblOrders);

            // Register databases in the federated engine.
            var engine = new FederatedEngine();
            engine.RegisterDatabase(db1);
            engine.RegisterDatabase(db2);
            engine.RegisterDatabase(db3);

            // 1. Simple SELECT * FROM Customers
            var allCustomers = engine.ExecuteQuery("SELECT * FROM Customers");
            Assert.AreEqual(3, allCustomers.Count, "All customers count mismatch.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in allCustomers) names.Add(row["Name"].ToString());
            Assert.IsTrue(names.SetEquals(new[] { "Alice", "Bob", "Carlos" }), "Customer names mismatch.");

            // 2. Projection with predicate
            var usCustomers = engine.ExecuteQuery("SELECT Id, Name FROM Customers WHERE Country = 'US'");
            Assert.AreEqual(1, usCustomers.Count, "US customers count mismatch.");
            Assert.AreEqual(1, usCustomers[0]["Id"], "US customer Id mismatch.");
            Assert.AreEqual("Alice", usCustomers[0]["Name"], "US customer Name mismatch.");

            // 3. Query a table that exists only in one database.
            var orders = engine.ExecuteQuery("SELECT OrderId, Amount FROM Orders");
            Assert.AreEqual(1, orders.Count, "Orders count mismatch.");
            Assert.AreEqual(100, orders[0]["OrderId"], "OrderId mismatch.");
            Assert.AreEqual(250.0, orders[0]["Amount"], "Amount mismatch.");

            // 4. Edge case: predicate column missing – should throw.
            bool threw = false;
            try
            {
                engine.ExecuteQuery("SELECT Id FROM Customers WHERE NonExistent = 'X'");
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }
            Assert.IsTrue(threw, "Expected exception for missing predicate column.");

            // 5. Edge case: requested column missing – should throw.
            threw = false;
            try
            {
                engine.ExecuteQuery("SELECT Unknown FROM Customers");
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }
            Assert.IsTrue(threw, "Expected exception for missing selected column.");

            // 6. Edge case: table not found – should throw.
            threw = false;
            try
            {
                engine.ExecuteQuery("SELECT * FROM NonExistingTable");
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }
            Assert.IsTrue(threw, "Expected exception for missing table.");

            Console.WriteLine("All federated engine unit tests passed.");
        }
    }
}
