using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Automation_Assignment.Data
{
    /// <summary>
    /// Centralizes environment URLs, file system paths, Excel sheet conventions,
    /// boundary thresholds, and shared adversarial payloads across the framework.
    /// </summary>
    public static class GlobalConstants
    {
        #region Application Endpoints & Timeouts

        public const string BaseUrl = "http://localhost:4200/";
        public const int DefaultTimeoutSeconds = 10;

        public static string HomePageUrl => BaseUrl;
        public static string RegisterUrl => $"{BaseUrl}register";
        public static string LoginUrl => $"{BaseUrl}login";

        // Backwards-compatible aliases used by existing test suites
        public static string RegisterPageUrl => RegisterUrl;
        public static string LoginPageUrl => LoginUrl;

        #endregion

        #region Reporting & TestData File Paths

        // Resolves to the solution/project root directory (three levels above bin\Debug\net9.0-windows)
        public static string ProjectRootPath => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\.."));
        public static string ReportFolderPath => Path.Combine(ProjectRootPath, "Reports");
        public static string ScreenshotsFolderPath => Path.Combine(ProjectRootPath, "Screenshots");
        public const string ReportFileName = "ExtentReport.html";

        public static string ReportFilePath => Path.Combine(ReportFolderPath, ReportFileName);

        public static string TestDataFolderPath => Path.Combine(ProjectRootPath, "TestData");
        public static string UsersDataExcelPath => Path.Combine(TestDataFolderPath, "UsersData.xlsx");
        public static string CatalogDataExcelPath => Path.Combine(TestDataFolderPath, "CatalogTestData.xlsx");

        #endregion

        #region Excel Sheet Names, ID Prefixes & Shared UI Literals

        public const string SearchKeywordsSheetName = "SearchKeywords";
        public const string SearchEntryIdPrefix = "SRC-";

        public const string DiscoveredBugsSheetName = "DiscoveredBugs";
        public const string BugIdPrefix = "BUG-";

        // Standard valid password used when generating synthetic customer accounts or stress probes
        public const string DefaultValidPassword = "EduShop@1234";

        // Exact empty-state text displayed in the catalog filter bar when 0 items match
        public const string ZeroProductsFoundMessage = "0 products found";

        #endregion

        #region Search & Boundary Thresholds

        public const int MaxSafeSearchQueryLength = 255;
        public const int ExtremeOverflowPayloadLength = 2048;

        // Characters that require boundary testing or stripping when building positive catalog queries
        public static readonly char[] SearchUnsafeCharacters = { '"', '<', '>', ';' };

        /// <summary>
        /// Fallback catalog titles used if live product scraping from the home page returns empty.
        /// </summary>
        public static readonly IReadOnlyList<string> EduShopCatalogProducts = new[]
        {
            "Laptop Pro 15\"",
            "Wireless Bluetooth Headphones",
            "Smartphone X12",
            "4K Smart TV 55\"",
            "Mechanical Keyboard",
            "Classic Denim Jacket",
            "Running Shoes Pro",
            "Casual Cotton T-Shirt",
            "Slim Fit Chinos",
            "Clean Code: A Handbook",
            "Design Patterns",
            "The Pragmatic Programmer",
            "Introduction to Algorithms",
            "Yoga Mat Premium",
            "Adjustable Dumbbells Set",
            "Mountain Bicycle",
            "Swimming Goggles Pro",
            "Air Fryer XL",
            "Coffee Maker Deluxe",
            "Non-Stick Cookware Set",
            "Robot Vacuum Cleaner",
            "Vitamin C Serum",
            "Electric Toothbrush Pro",
            "Hair Dryer Professional",
            "Admin Wireless Mouse"
        };

        /// <summary>
        /// Strips unsafe punctuation (such as quotes) from a raw product title so positive
        /// search cases verify exact catalog matching without triggering parser edge cases.
        /// </summary>
        public static string NormalizeSearchTerm(string rawTerm) =>
            string.IsNullOrWhiteSpace(rawTerm)
                ? string.Empty
                : new string(rawTerm.Where(ch => !SearchUnsafeCharacters.Contains(ch)).ToArray()).Trim();

        #endregion

        #region Shared Adversarial & Boundary Stress Vectors (SEL-01, SEL-02, SEL-03)

        /// <summary>
        /// Represents a single security, encoding, or buffer-overflow probe used by the audit engine.
        /// </summary>
        public record AdversarialVector(
            string VectorId,
            string Category,
            string Payload,
            string ExpectedSafeBehavior);

        /// <summary>
        /// Reusable attack and edge-case vectors executed across Registration, Login, and Search workflows
        /// to uncover unhandled exceptions, injection flaws, or viewport layout overflows.
        /// </summary>
        public static readonly IReadOnlyList<AdversarialVector> SharedAdversarialVectors = new[]
        {
            new AdversarialVector("VEC-01", "SqlLikeWildcard", "%", "Must treat '%' as literal text, not dump full catalog"),
            new AdversarialVector("VEC-02", "SqlLikeSingleCharWildcard", "____", "Must treat '_' as literal text, not match 4-letter items"),
            new AdversarialVector("VEC-03", "SqlAuthBypassProbe", "' OR '1'='1' --", "Must reject or return 0 results without SQL error"),
            new AdversarialVector("VEC-04", "XssScriptTagProbe", "<script>window.__xssFired=true;</script>", "Must sanitize HTML/JS without executing script"),
            new AdversarialVector("VEC-05", "XssImgOnErrorProbe", "\" onmouseover=\"alert(1)\" autofocus=\"", "Must escape attribute quotes safely"),
            new AdversarialVector("VEC-06", "BackslashAndJsonEscape", "\\\"}\\]", "Must not break backend JSON/query parser"),
            new AdversarialVector("VEC-07", "UnicodeRtlAndEmoji", "لوحة مفاتيح 🚀 \u202Eevil", "Must handle UTF-8, RTL Arabic, and emojis cleanly"),
            new AdversarialVector("VEC-08", "ControlCharsAndWhitespace", "   \t\r\n   ", "Must trim or safely handle pure whitespace/control chars"),
            new AdversarialVector("VEC-09", "BufferOverflow512", new string('X', 512), "Must enforce max length or reject gracefully without crash"),
            new AdversarialVector("VEC-10", "ExtremeOverflow2048", new string('Z', ExtremeOverflowPayloadLength), "Must not freeze UI or return HTTP 500 on 2KB input")
        };

        #endregion

        // PostgreSQL Database Verification (SEL-04 / SEL-05 / SEL-06)
        public const string PostgresConnectionString =
            "Host=localhost;Port=5433;Database=ecommerce_db;Username=postgres;Password=postgres123";

        // Category Verification Sheet Constants (SEL-04)
        public const string CategoryFiltersSheetName = "CategoryFilters";
        public const string CategoryEntryIdPrefix = "CAT-";

        // Cart Verification Constants (SEL-05)
        public const string CartPageUrl = BaseUrl + "cart";
        public const string CartScenariosSheetName = "CartScenarios";
        public const string CartEntryIdPrefix = "CART-";

        // Cart Quantity Validation Constants (SEL-06)
        public const string ApiBaseUrl = "http://localhost:5000/api";
        public const string CartQuantitiesSheetName = "CartQuantities";
        public const string QuantityEntryIdPrefix = "QTY-";
    }
}