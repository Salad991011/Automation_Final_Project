using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using ClosedXML.Excel;

namespace Automation_Assignment.AssistantMethod
{
    /// <summary>
    /// Represents a single catalog search test case row stored in the
    /// <c>SearchKeywords</c> sheet of <c>CatalogTestData.xlsx</c>.
    /// </summary>
    public class SearchKeywordRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string ActorCredentialId { get; set; } = string.Empty;
        public string ActorEmail { get; set; } = string.Empty;
        public string ActorPassword { get; set; } = string.Empty;
        public string CaseType { get; set; } = string.Empty;
        public string Keyword { get; set; } = string.Empty;
        public string ExpectedResultType { get; set; } = "Found";
        public string ExpectedNote { get; set; } = string.Empty;
    }

    /// <summary>
    /// Domain assistant responsible for generating positive, boundary, and negative catalog
    /// search test cases in <c>CatalogTestData.xlsx</c> and resolving active customer actors.
    /// </summary>
    public static class CatalogAssistant
    {
        private static readonly string[] SearchHeaders =
        {
            "Entry_ID",
            "ActorCredential_ID",
            "ActorEmail",
            "ActorPassword",
            "CaseType",
            "SearchKeyword",
            "ExpectedResultType",
            "ExpectedNote"
        };

        /// <summary>
        /// Builds dynamic search test cases (live catalog titles, special-character boundaries,
        /// case/partial matching, and negative/overflow probes), persists them to
        /// <c>CatalogTestData.xlsx -> SearchKeywords</c>, and returns the saved rows.
        /// </summary>
        public static List<SearchKeywordRecord> GenerateAndGetSearchKeywords(
            int randomProductCount = 3,
            IEnumerable<string>? liveCatalogTitles = null)
        {
            if (randomProductCount < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(randomProductCount),
                    "At least 1 catalog product must be selected.");
            }

            List<LoginCredentialRecord> activeUsers = EnsureAndGetActiveUsers();

            List<string> candidatePool = (liveCatalogTitles ?? GlobalConstants.EduShopCatalogProducts)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (candidatePool.Count == 0)
            {
                candidatePool = GlobalConstants.EduShopCatalogProducts.ToList();
            }

            List<(string CaseType, string Keyword, string ExpectedResultType, string Note)> specs =
                BuildSearchTestSpecs(candidatePool, randomProductCount);

            var records = new List<SearchKeywordRecord>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                LoginCredentialRecord actor = activeUsers[i % activeUsers.Count];
                var spec = specs[i];

                records.Add(new SearchKeywordRecord
                {
                    EntryId = $"{GlobalConstants.SearchEntryIdPrefix}{i + 1:D2}",
                    ActorCredentialId = actor.EntryId,
                    ActorEmail = actor.Email,
                    ActorPassword = actor.Password,
                    CaseType = spec.CaseType,
                    Keyword = spec.Keyword,
                    ExpectedResultType = spec.ExpectedResultType,
                    ExpectedNote = spec.Note
                });
            }

            ExcelWorkbookHelper.WriteRowsToSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.SearchKeywordsSheetName,
                SearchHeaders,
                records,
                WriteSearchKeywordRow);

            return ReadAllSearchKeywords();
        }

        /// <summary>
        /// Reads all persisted search test cases from <c>CatalogTestData.xlsx -> SearchKeywords</c>.
        /// </summary>
        public static List<SearchKeywordRecord> ReadAllSearchKeywords()
        {
            return ExcelWorkbookHelper.ReadRowsFromSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.SearchKeywordsSheetName,
                ReadSearchKeywordRow);
        }

        /// <summary>
        /// Returns active customer credentials from <c>UsersData.xlsx</c> (<c>IsCurrentlyUsed = true</c>),
        /// falling back to any valid saved credentials if none are flagged active.
        /// </summary>
        public static List<LoginCredentialRecord> EnsureAndGetActiveUsers()
        {
            List<LoginCredentialRecord> existingUsers = TryReadUsersFromLoginInfo();
            if (existingUsers.Count == 0)
            {
                throw new InvalidOperationException(
                    "No registered customer credentials found in UsersData.xlsx. Run SEL-02 (Registration) first.");
            }

            List<LoginCredentialRecord> active = existingUsers.Where(u => u.IsCurrentlyUsed).ToList();
            return active.Count > 0 ? active : existingUsers;
        }

        /// <summary>
        /// Builds positive, boundary, and negative search test cases dynamically from live catalog titles.
        /// </summary>
        private static List<(string CaseType, string Keyword, string ExpectedResultType, string Note)> BuildSearchTestSpecs(
            IReadOnlyList<string> candidatePool,
            int randomProductCount)
        {
            var specs = new List<(string CaseType, string Keyword, string ExpectedResultType, string Note)>();

            // 1. Random live catalog products (normalized against unsafe characters like quotes)
            int takeCount = Math.Min(randomProductCount, candidatePool.Count);
            List<string> randomProducts = candidatePool
                .OrderBy(_ => Random.Shared.Next())
                .Take(takeCount)
                .ToList();

            foreach (string rawProduct in randomProducts)
            {
                specs.Add((
                    "ValidCatalogProduct",
                    GlobalConstants.NormalizeSearchTerm(rawProduct),
                    "Found",
                    $"Live catalog match for '{rawProduct}'"));
            }

            // 2. Boundary cases for catalog titles containing quote/unsafe characters (e.g., 15")
            string? unsafeCharProduct = candidatePool
                .FirstOrDefault(p => p.IndexOfAny(GlobalConstants.SearchUnsafeCharacters) >= 0);

            if (!string.IsNullOrWhiteSpace(unsafeCharProduct))
            {
                specs.Add((
                    "RawQuoteCharacterBoundary",
                    unsafeCharProduct,
                    "Found",
                    $"Raw special-character product search for '{unsafeCharProduct}'"));

                specs.Add((
                    "NormalizedQuoteProduct",
                    GlobalConstants.NormalizeSearchTerm(unsafeCharProduct),
                    "Found",
                    $"Normalized search without unsafe characters for '{unsafeCharProduct}'"));
            }

            // 3. Colon punctuation boundary (e.g., "Clean Code: A Handbook")
            string? colonProduct = candidatePool.FirstOrDefault(p => p.Contains(':'));
            if (!string.IsNullOrWhiteSpace(colonProduct))
            {
                specs.Add((
                    "ColonPunctuationBoundary",
                    GlobalConstants.NormalizeSearchTerm(colonProduct),
                    "Found",
                    $"Punctuation boundary match for '{colonProduct}'"));
            }

            // 4. Case-insensitive & partial token search derived from live catalog products
            string sampleProduct = GlobalConstants.NormalizeSearchTerm(randomProducts[0]);
            specs.Add((
                "CaseInsensitiveSearch",
                sampleProduct.ToLowerInvariant(),
                "Found",
                $"Lowercase query for '{sampleProduct}'"));

            string partialToken = sampleProduct
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .OrderByDescending(w => w.Length)
                .FirstOrDefault() ?? sampleProduct;

            specs.Add((
                "PartialSubstringSearch",
                partialToken,
                "Found",
                $"Partial token '{partialToken}' extracted from '{sampleProduct}'"));

            // 5. Negative, whitespace, injection, and buffer-overflow boundary cases
            specs.Add(("NonExistentProduct", "QuantumHoverboard999", "Empty", "Unknown product keyword should return 0 products"));
            specs.Add(("WhitespaceOnlyQuery", "   ", "AllOrSafe", "Whitespace-only search must keep UI intact without crashing"));
            specs.Add(("SpecialCharactersInjectionProbe", "' OR 1=1 -- <script>alert(1)</script>", "Empty", "Special/HTML/SQL characters must safely return 0 results"));
            specs.Add((
                "BufferOverflowLongPayload",
                new string('A', GlobalConstants.MaxSafeSearchQueryLength * 2),
                "Empty",
                $"Oversized ({GlobalConstants.MaxSafeSearchQueryLength * 2}-char) payload must not crash UI or backend"));

            return specs;
        }

        private static void WriteSearchKeywordRow(IXLWorksheet sheet, int row, SearchKeywordRecord record)
        {
            sheet.Cell(row, 1).Value = record.EntryId;
            sheet.Cell(row, 2).Value = record.ActorCredentialId;
            sheet.Cell(row, 3).Value = record.ActorEmail;
            sheet.Cell(row, 4).Value = record.ActorPassword;
            sheet.Cell(row, 5).Value = record.CaseType;
            sheet.Cell(row, 6).Value = record.Keyword;
            sheet.Cell(row, 7).Value = record.ExpectedResultType;
            sheet.Cell(row, 8).Value = record.ExpectedNote;
        }

        private static SearchKeywordRecord? ReadSearchKeywordRow(IXLWorksheet sheet, int row)
        {
            string entryId = sheet.Cell(row, 1).GetString().Trim();
            string caseType = sheet.Cell(row, 5).GetString().Trim();

            if (string.IsNullOrWhiteSpace(entryId) && string.IsNullOrWhiteSpace(caseType))
            {
                return null;
            }

            return new SearchKeywordRecord
            {
                EntryId = entryId,
                ActorCredentialId = sheet.Cell(row, 2).GetString().Trim(),
                ActorEmail = sheet.Cell(row, 3).GetString().Trim(),
                ActorPassword = sheet.Cell(row, 4).GetString().Trim(),
                CaseType = caseType,
                Keyword = sheet.Cell(row, 6).GetString(),
                ExpectedResultType = sheet.Cell(row, 7).GetString().Trim(),
                ExpectedNote = sheet.Cell(row, 8).GetString().Trim()
            };
        }

        private static List<LoginCredentialRecord> TryReadUsersFromLoginInfo()
        {
            if (!File.Exists(GlobalConstants.UsersDataExcelPath))
            {
                return new List<LoginCredentialRecord>();
            }

            try
            {
                return RegistrationAssistant.GetAllLoginCredentials()
                    .Where(c => !string.IsNullOrWhiteSpace(c.Email) && !string.IsNullOrWhiteSpace(c.Password))
                    .ToList();
            }
            catch
            {
                return new List<LoginCredentialRecord>();
            }
        }
    }
}