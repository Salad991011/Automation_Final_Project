using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using ClosedXML.Excel;

namespace Automation_Assignment.AssistantMethod
{
    /// <summary>
    /// Represents a single Add-to-Cart test scenario stored in the
    /// <c>CartScenarios</c> sheet of <c>CatalogTestData.xlsx</c>.
    /// </summary>
    public class CartScenarioRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string ActorCredentialId { get; set; } = string.Empty;
        public string ActorEmail { get; set; } = string.Empty;
        public string ActorPassword { get; set; } = string.Empty;
        public string CaseType { get; set; } = string.Empty;
        public string PrimaryProductName { get; set; } = string.Empty;
        public int PrimaryQuantity { get; set; } = 1;
        public string SecondaryProductName { get; set; } = string.Empty;
        public int SecondaryQuantity { get; set; }
        public decimal ExpectedTotalPrice { get; set; }
        public string ExpectedNote { get; set; } = string.Empty;
    }

    /// <summary>
    /// Domain assistant responsible for generating positive, discount-calculation, multi-quantity,
    /// multi-item total, and out-of-stock boundary scenarios in <c>CatalogTestData.xlsx -> CartScenarios</c>
    /// using live PostgreSQL product data and active customer credentials.
    /// </summary>
    public static class CartAssistant
    {
        private static readonly string[] CartHeaders =
        {
            "Entry_ID",
            "ActorCredential_ID",
            "ActorEmail",
            "ActorPassword",
            "CaseType",
            "PrimaryProductName",
            "PrimaryQuantity",
            "SecondaryProductName",
            "SecondaryQuantity",
            "ExpectedTotalPrice",
            "ExpectedNote"
        };

        /// <summary>
        /// Builds data-driven cart scenarios from authoritative PostgreSQL products,
        /// persists them to <c>CatalogTestData.xlsx -> CartScenarios</c>, and returns the saved rows.
        /// </summary>
        public static List<CartScenarioRecord> GenerateAndGetCartScenarios(
            IReadOnlyList<DbProductRecord> activeDbProducts)
        {
            if (activeDbProducts == null || activeDbProducts.Count == 0)
            {
                throw new ArgumentException("At least one active database product is required.", nameof(activeDbProducts));
            }

            List<LoginCredentialRecord> activeUsers = CatalogAssistant.EnsureAndGetActiveUsers();
            List<DbProductRecord> inStockProducts = activeDbProducts
                .Where(p => p.IsActive && p.Stock > 0)
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (inStockProducts.Count < 2)
            {
                throw new InvalidOperationException(
                    $"Expected at least 2 in-stock active products in PostgreSQL, found {inStockProducts.Count}.");
            }

            DbProductRecord regularProduct = inStockProducts
                .FirstOrDefault(p => p.DiscountPercentage == 0m)
                ?? inStockProducts[0];

            DbProductRecord discountedProduct = inStockProducts
                .FirstOrDefault(p => p.DiscountPercentage > 0m && p.Id != regularProduct.Id)
                ?? inStockProducts.First(p => p.Id != regularProduct.Id);

            DbProductRecord multiQtyProduct = inStockProducts
                .Where(p => p.Stock >= 3)
                .OrderByDescending(p => p.DiscountPercentage)
                .FirstOrDefault()
                ?? inStockProducts.OrderByDescending(p => p.Stock).First();

            int targetMultiQty = Math.Min(3, multiQtyProduct.Stock);

            DbProductRecord? outOfStockProduct = activeDbProducts
                .FirstOrDefault(p => p.IsActive && p.Stock <= 0);

            var specs = new List<(
                string CaseType,
                string PrimaryName,
                int PrimaryQty,
                string SecondaryName,
                int SecondaryQty,
                decimal ExpectedTotal,
                string Note)>
            {
                (
                    "AddRegularProduct",
                    regularProduct.Name,
                    1,
                    string.Empty,
                    0,
                    regularProduct.ComputeExpectedLineTotal(1),
                    $"Single unit of '{regularProduct.Name}' (Price=${regularProduct.Price:F2}, Discount={regularProduct.DiscountPercentage:F0}%)"
                ),
                (
                    "AddDiscountedProduct",
                    discountedProduct.Name,
                    1,
                    string.Empty,
                    0,
                    discountedProduct.ComputeExpectedLineTotal(1),
                    $"Single discounted unit of '{discountedProduct.Name}' (Price=${discountedProduct.Price:F2}, Discount={discountedProduct.DiscountPercentage:F0}%)"
                ),
                (
                    "MultiQuantityDiscountLine",
                    multiQtyProduct.Name,
                    targetMultiQty,
                    string.Empty,
                    0,
                    multiQtyProduct.ComputeExpectedLineTotal(targetMultiQty),
                    $"{targetMultiQty} units of '{multiQtyProduct.Name}' (Price=${multiQtyProduct.Price:F2}, Discount={multiQtyProduct.DiscountPercentage:F0}%)"
                ),
                (
                    "MultiItemCartTotal",
                    regularProduct.Name,
                    1,
                    discountedProduct.Name,
                    1,
                    regularProduct.ComputeExpectedLineTotal(1) + discountedProduct.ComputeExpectedLineTotal(1),
                    $"Combined cart total for '{regularProduct.Name}' + '{discountedProduct.Name}'"
                )
            };

            if (outOfStockProduct != null)
            {
                specs.Add((
                    "OutOfStockAddDisabled",
                    outOfStockProduct.Name,
                    0,
                    string.Empty,
                    0,
                    0m,
                    $"Verify out-of-stock product '{outOfStockProduct.Name}' (Stock={outOfStockProduct.Stock}) disables Add button"
                ));
            }

            var records = new List<CartScenarioRecord>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                LoginCredentialRecord actor = activeUsers[i % activeUsers.Count];
                var spec = specs[i];

                records.Add(new CartScenarioRecord
                {
                    EntryId = $"{GlobalConstants.CartEntryIdPrefix}{i + 1:D2}",
                    ActorCredentialId = actor.EntryId,
                    ActorEmail = actor.Email,
                    ActorPassword = actor.Password,
                    CaseType = spec.CaseType,
                    PrimaryProductName = spec.PrimaryName,
                    PrimaryQuantity = spec.PrimaryQty,
                    SecondaryProductName = spec.SecondaryName,
                    SecondaryQuantity = spec.SecondaryQty,
                    ExpectedTotalPrice = spec.ExpectedTotal,
                    ExpectedNote = spec.Note
                });
            }

            ExcelWorkbookHelper.WriteRowsToSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.CartScenariosSheetName,
                CartHeaders,
                records,
                WriteCartScenarioRow);

            return ReadAllCartScenarios();
        }

        /// <summary>
        /// Reads all persisted cart scenarios from <c>CatalogTestData.xlsx -> CartScenarios</c>.
        /// </summary>
        public static List<CartScenarioRecord> ReadAllCartScenarios()
        {
            return ExcelWorkbookHelper.ReadRowsFromSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.CartScenariosSheetName,
                ReadCartScenarioRow);
        }

        private static void WriteCartScenarioRow(IXLWorksheet sheet, int row, CartScenarioRecord record)
        {
            sheet.Cell(row, 1).Value = record.EntryId;
            sheet.Cell(row, 2).Value = record.ActorCredentialId;
            sheet.Cell(row, 3).Value = record.ActorEmail;
            sheet.Cell(row, 4).Value = record.ActorPassword;
            sheet.Cell(row, 5).Value = record.CaseType;
            sheet.Cell(row, 6).Value = record.PrimaryProductName;
            sheet.Cell(row, 7).Value = record.PrimaryQuantity;
            sheet.Cell(row, 8).Value = record.SecondaryProductName;
            sheet.Cell(row, 9).Value = record.SecondaryQuantity;
            sheet.Cell(row, 10).Value = record.ExpectedTotalPrice.ToString("F2", CultureInfo.InvariantCulture);
            sheet.Cell(row, 11).Value = record.ExpectedNote;
        }

        private static CartScenarioRecord? ReadCartScenarioRow(IXLWorksheet sheet, int row)
        {
            string entryId = sheet.Cell(row, 1).GetString().Trim();
            string caseType = sheet.Cell(row, 5).GetString().Trim();

            if (string.IsNullOrWhiteSpace(entryId) && string.IsNullOrWhiteSpace(caseType))
            {
                return null;
            }

            int.TryParse(sheet.Cell(row, 7).GetString().Trim(), out int primaryQty);
            int.TryParse(sheet.Cell(row, 9).GetString().Trim(), out int secondaryQty);
            decimal.TryParse(
                sheet.Cell(row, 10).GetString().Trim(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out decimal expectedTotal);

            return new CartScenarioRecord
            {
                EntryId = entryId,
                ActorCredentialId = sheet.Cell(row, 2).GetString().Trim(),
                ActorEmail = sheet.Cell(row, 3).GetString().Trim(),
                ActorPassword = sheet.Cell(row, 4).GetString().Trim(),
                CaseType = caseType,
                PrimaryProductName = sheet.Cell(row, 6).GetString().Trim(),
                PrimaryQuantity = primaryQty,
                SecondaryProductName = sheet.Cell(row, 8).GetString().Trim(),
                SecondaryQuantity = secondaryQty,
                ExpectedTotalPrice = expectedTotal,
                ExpectedNote = sheet.Cell(row, 11).GetString().Trim()
            };
        }
    }
}