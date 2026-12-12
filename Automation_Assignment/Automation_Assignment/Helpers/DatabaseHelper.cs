using System;
using System.Collections.Generic;
using Automation_Assignment.Data;
using Npgsql;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Lightweight database DTO representing an active catalog category and its active product count.
    /// </summary>
    public class DbCategorySummary
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int ActiveProductCount { get; set; }
    }

    /// <summary>
    /// Lightweight database DTO representing a product row joined with its parent category.
    /// </summary>
    public class DbProductRecord
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// Encapsulates read-only PostgreSQL verification queries against <c>ecommerce_db</c>
    /// (Docker container <c>edushop_postgres</c> on host port <c>5433</c>) so UI assertions
    /// can cross-check displayed products, counts, and categories against authoritative DB state.
    /// </summary>
    public static class DatabaseHelper
    {
        /// <summary>
        /// Retrieves all active categories from <c>"Categories"</c> along with the count of
        /// active products belonging to each category.
        /// </summary>
        public static List<DbCategorySummary> GetActiveCategoriesWithCounts(
            string connectionString = GlobalConstants.PostgresConnectionString)
        {
            const string sql = @"
                SELECT c.""Id"",
                       c.""Name"",
                       c.""IsActive"",
                       COUNT(p.""Id"")::int AS ""ActiveProductCount""
                FROM ""Categories"" c
                LEFT JOIN ""Products"" p
                       ON p.""CategoryId"" = c.""Id""
                      AND p.""IsActive"" = TRUE
                WHERE c.""IsActive"" = TRUE
                GROUP BY c.""Id"", c.""Name"", c.""IsActive""
                ORDER BY c.""Name"";";

            var results = new List<DbCategorySummary>();
            using var conn = new NpgsqlConnection(connectionString);
            conn.Open();

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new DbCategorySummary
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1).Trim(),
                    IsActive = reader.GetBoolean(2),
                    ActiveProductCount = reader.GetInt32(3)
                });
            }

            return results;
        }

        /// <summary>
        /// Retrieves all active products belonging to <paramref name="categoryName"/>
        /// (or all active products across active categories when <paramref name="categoryName"/> is null/empty).
        /// </summary>
        public static List<DbProductRecord> GetActiveProductsByCategory(
            string? categoryName,
            string connectionString = GlobalConstants.PostgresConnectionString)
        {
            bool filterByCategory = !string.IsNullOrWhiteSpace(categoryName);

            string sql = filterByCategory
                ? @"
                    SELECT p.""Id"", p.""Name"", p.""Price"", p.""Stock"",
                           p.""CategoryId"", c.""Name"" AS ""CategoryName"", p.""IsActive""
                    FROM ""Products"" p
                    INNER JOIN ""Categories"" c ON c.""Id"" = p.""CategoryId""
                    WHERE p.""IsActive"" = TRUE
                      AND c.""IsActive"" = TRUE
                      AND LOWER(TRIM(c.""Name"")) = LOWER(TRIM(@categoryName))
                    ORDER BY p.""Name"";"
                : @"
                    SELECT p.""Id"", p.""Name"", p.""Price"", p.""Stock"",
                           p.""CategoryId"", c.""Name"" AS ""CategoryName"", p.""IsActive""
                    FROM ""Products"" p
                    INNER JOIN ""Categories"" c ON c.""Id"" = p.""CategoryId""
                    WHERE p.""IsActive"" = TRUE
                      AND c.""IsActive"" = TRUE
                    ORDER BY p.""Name"";";

            var results = new List<DbProductRecord>();
            using var conn = new NpgsqlConnection(connectionString);
            conn.Open();

            using var cmd = new NpgsqlCommand(sql, conn);
            if (filterByCategory)
            {
                cmd.Parameters.AddWithValue("categoryName", categoryName!.Trim());
            }

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new DbProductRecord
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1).Trim(),
                    Price = reader.GetDecimal(2),
                    Stock = reader.GetInt32(3),
                    CategoryId = reader.GetInt32(4),
                    CategoryName = reader.GetString(5).Trim(),
                    IsActive = reader.GetBoolean(6)
                });
            }

            return results;
        }
    }
}