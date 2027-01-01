using System;
using System.Collections.Generic;
using FederatedDemo;

namespace FederatedDemo
{
    internal static class Program
    {
        private static void Main()
        {
            // Build first autonomous database (relational‑style).
            var dbA = new Database("Alpha");
            var tableEmployees = new Table("Employees");
            tableEmployees.Insert(new Row(new Dictionary<string, object>
            {
                { "Id", 1 },
                { "Name", "Alice" },
                { "Dept", "HR" }
            }));
            tableEmployees.Insert(new Row(new Dictionary<string, object>
            {
                { "Id", 2 },
                { "Name", "Bob" },
                { "Dept", "Engineering" }
            }));
            dbA.AddTable(tableEmployees);

            // Build second autonomous database (different schema).
            var dbB = new Database("Beta");
            var tableStaff = new Table("Staff");
            tableStaff.Insert(new Row(new Dictionary<string, object>
            {
                { "StaffId", 100 },
                { "FullName", "Charlie" },
                { "Division", "Engineering" }
            }));
            tableStaff.Insert(new Row(new Dictionary<string, object>
            {
                { "StaffId", 101 },
                { "FullName", "Dana" },
                { "Division", "Marketing" }
            }));
            dbB.AddTable(tableStaff);

            // Initialise federated engine and register databases.
            var engine = new FederatedEngine();
            engine.RegisterDatabase(dbA);
            engine.RegisterDatabase(dbB);

            // ---------- Unit Test 1: Full‑row retrieval ----------
            var q1 = new Query("Alpha", "Employees");
            var result1 = engine.ExecuteQuery(q1);
            if (result1.Count != 2) throw new Exception("Test 1 failed: expected 2 rows.");
            if ((int)result1[0]["Id"] != 1) throw new Exception("Test 1 failed: first row Id mismatch.");

            // ---------- Unit Test 2: Projection ----------
            var q2 = new Query("Alpha", "Employees", columns: new List<string> { "Name", "Dept" });
            var result2 = engine.ExecuteQuery(q2);
            if (result2.Count != 2) throw new Exception("Test 2 failed: expected 2 rows.");
            if (!result2[1].Values.ContainsKey("Dept")) throw new Exception("Test 2 failed: missing projected column.");

            // ---------- Unit Test 3: Predicate filtering ----------
            var q3 = new Query(
                "Beta",
                "Staff",
                columns: new List<string> { "FullName" },
                predicate: row => (string)row["Division"] == "Engineering");
            var result3 = engine.ExecuteQuery(q3);
            if (result3.Count != 1) throw new Exception("Test 3 failed: expected 1 row.");
            if ((string)result3[0]["FullName"] != "Charlie") throw new Exception("Test 3 failed: filtered row mismatch.");

            // ---------- Unit Test 4: Missing column in projection ----------
            bool caughtMissingColumn = false;
            try
            {
                var q4 = new Query("Alpha", "Employees", columns: new List<string> { "Salary" });
                engine.ExecuteQuery(q4);
            }
            catch (KeyNotFoundException)
            {
                caughtMissingColumn = true;
            }
            if (!caughtMissingColumn) throw new Exception("Test 4 failed: expected KeyNotFoundException for missing column.");

            // ---------- Unit Test 5: Non‑existent table ----------
            bool caughtMissingTable = false;
            try
            {
                var q5 = new Query("Alpha", "NonExistent");
                engine.ExecuteQuery(q5);
            }
            catch (KeyNotFoundException)
            {
                caughtMissingTable = true;
            }
            if (!caughtMissingTable) throw new Exception("Test 5 failed: expected KeyNotFoundException for missing table.");

            // ---------- Unit Test 6: Non‑existent database ----------
            bool caughtMissingDb = false;
            try
            {
                var q6 = new Query("Gamma", "Anything");
                engine.ExecuteQuery(q6);
            }
            catch (KeyNotFoundException)
            {
                caughtMissingDb = true;
            }
            if (!caughtMissingDb) throw new Exception("Test 6 failed: expected KeyNotFoundException for missing database.");

            // ---------- Demo Output ----------
            Console.WriteLine("All unit tests passed. Sample query results:");
            foreach (var row in result3)
            {
                Console.WriteLine($"- {row["FullName"]}");
            }
        }
    }
}
