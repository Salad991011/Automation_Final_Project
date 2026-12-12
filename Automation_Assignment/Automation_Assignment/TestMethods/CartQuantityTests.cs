using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// SEL-06: Data-driven Cart Quantity Validation suite reading valid, boundary, and invalid
    /// quantity test cases from <c>CatalogTestData.xlsx -> CartQuantities</c>.
    /// Verifies subtotal/total updates for valid quantities and server rejection
    /// for zero, negative, and over-stock quantities.
    /// </summary>
    [TestClass]
    public class CartQuantityTests
    {
        [TestMethod]
        [TestCategory("SEL-06")]
        public void SEL06_ValidateCartQuantitiesAndSubtotalsFromExcel()
        {
            ExtentReportManager.CreateTest(
                nameof(SEL06_ValidateCartQuantitiesAndSubtotalsFromExcel),
                "Validates CartQuantities (QTY-xx) subtotals, min-quantity guardrails, and PUT /api/cart/items/{id} boundary rejections.");

            string activeCaseId = nameof(SEL06_ValidateCartQuantitiesAndSubtotalsFromExcel);
            string activeCaseTag = $"[{nameof(SEL06_ValidateCartQuantitiesAndSubtotalsFromExcel)}]";

            try
            {
                // Arrange: Query authoritative PostgreSQL products and persist QTY-xx rows to Excel
                List<DbProductRecord> activeDbProducts = DatabaseHelper.GetActiveProductsByCategory(null);
                Assert.IsTrue(
                    activeDbProducts.Count > 0,
                    "Expected active products in PostgreSQL 'Products' table for SEL-06.");

                List<CartQuantityScenarioRecord> quantityCases =
                    CartAssistant.GenerateAndGetCartQuantityScenarios(activeDbProducts);
                Assert.IsTrue(
                    quantityCases.Count > 0,
                    "Expected quantity validation rows in CatalogTestData.xlsx -> CartQuantities.");

                ExtentReportManager.LogInfo($"Loaded {quantityCases.Count} CartQuantities scenario(s) from Excel.");

                var loginPage = new LoginPage(ManageDriver.driver);
                var homePage = new HomePage(ManageDriver.driver);
                var cartPage = new CartPage(ManageDriver.driver);
                string activeEmail = string.Empty;

                foreach (CartQuantityScenarioRecord testCase in quantityCases)
                {
                    activeCaseId = testCase.EntryId;
                    activeCaseTag =
                        $"[{testCase.EntryId} | {testCase.ActorCredentialId} | {testCase.CaseType} | ReqQty={testCase.RequestedQuantity}]";

                    ExtentReportManager.LogInfo(
                        $"Starting {activeCaseTag} -> Product='{testCase.ProductName}' (ID={testCase.ProductId}, Stock={testCase.AvailableStock}), ExpectedOutcome={testCase.ExpectedOutcome}, ExpectedSubtotal={testCase.ExpectedSubtotal:F2}");

                    activeEmail = TestSessionHelper.EnsureAuthenticatedActor(
                        ManageDriver.driver!,
                        loginPage,
                        activeEmail,
                        testCase.ActorEmail,
                        testCase.ActorPassword,
                        activeCaseTag);

                    // Reset cart to empty and seed 1 baseline unit of the target product
                    cartPage.NavigateToCart();
                    cartPage.ClearCartIfNotEmpty();

                    homePage.NavigateToHome();
                    homePage.AddProductToCartByTitle(testCase.ProductName);
                    cartPage.NavigateToCart();

                    bool expectAccepted = testCase.ExpectedOutcome.Equals("Accepted", StringComparison.OrdinalIgnoreCase);

                    if (expectAccepted)
                    {
                        AssertValidQuantityUpdatesSubtotal(homePage, cartPage, testCase, activeCaseTag);
                    }
                    else
                    {
                        AssertInvalidQuantityIsRejected(homePage, cartPage, testCase, activeCaseTag);
                    }

                    cartPage.ClearCartIfNotEmpty();
                    ExtentReportManager.LogPass($"{activeCaseTag} passed.");
                }

                loginPage.LogoutIfPresent();
                ExtentReportManager.LogPass("SEL-06 completed all CartQuantities scenarios successfully.");
            }
            catch (Exception ex)
            {
                ExtentReportManager.LogFailureWithScreenshot(
                    ManageDriver.driver,
                    activeCaseId,
                    $"{activeCaseTag} failed: {ex.GetType().Name} - {ex.Message}");
                throw;
            }
        }

        private static void AssertValidQuantityUpdatesSubtotal(
            HomePage homePage,
            CartPage cartPage,
            CartQuantityScenarioRecord testCase,
            string caseTag)
        {
            if (testCase.RequestedQuantity > 1)
            {
                cartPage.SetProductQuantityViaStepper(testCase.ProductName, testCase.RequestedQuantity);
            }

            RenderedCartItem? lineItem = cartPage.GetRenderedCartItems()
                .FirstOrDefault(i => string.Equals(i.Title, testCase.ProductName, StringComparison.OrdinalIgnoreCase));

            Assert.IsNotNull(lineItem, $"{caseTag} cart row '{testCase.ProductName}' disappeared after quantity update.");
            Assert.AreEqual(
                testCase.RequestedQuantity,
                lineItem.Quantity,
                $"{caseTag} displayed row quantity mismatch.");

            // Verify Order Summary subtotal, grand total, line total, and navbar badge all match expected subtotal
            Assert.AreEqual(
                testCase.ExpectedSubtotal,
                lineItem.LineTotalPrice,
                $"{caseTag} line total (${lineItem.LineTotalPrice:F2}) mismatch.");

            Assert.AreEqual(
                testCase.ExpectedSubtotal,
                cartPage.GetOrderSummarySubtotal(),
                $"{caseTag} Order Summary subtotal mismatch.");

            Assert.AreEqual(
                testCase.ExpectedSubtotal,
                cartPage.GetOrderSummaryTotal(),
                $"{caseTag} Order Summary grand total mismatch.");

            Assert.AreEqual(
                testCase.RequestedQuantity,
                homePage.GetNavbarCartBadgeCount(),
                $"{caseTag} navbar cart badge count mismatch.");

            // Verify boundary button state at min (1); upper stock-cap UI defect is audited in SystemStressAuditTests
            if (testCase.RequestedQuantity == 1)
            {
                Assert.IsFalse(
                    cartPage.IsDecrementButtonEnabled(testCase.ProductName),
                    $"{caseTag} '-' button must be disabled when quantity == 1.");
            }

            // Cross-check PostgreSQL CartItems persistence
            List<DbCartItemRecord> dbItems = DatabaseHelper.GetPersistedCartItemsForUser(testCase.ActorEmail);
            DbCartItemRecord? dbRow = dbItems.FirstOrDefault(c => c.ProductId == testCase.ProductId);
            Assert.IsNotNull(dbRow, $"{caseTag} row missing in PostgreSQL 'CartItems'.");
            Assert.AreEqual(
                testCase.RequestedQuantity,
                dbRow.Quantity,
                $"{caseTag} PostgreSQL 'CartItems' quantity mismatch.");

            ExtentReportManager.LogInfo(
                $"{caseTag} verified UI Qty={lineItem.Quantity}, LineTotal=${lineItem.LineTotalPrice:F2}, OrderSummary=${cartPage.GetOrderSummaryTotal():F2}, and DB Qty={dbRow.Quantity}.");
        }

        private static void AssertInvalidQuantityIsRejected(
            HomePage homePage,
            CartPage cartPage,
            CartQuantityScenarioRecord testCase,
            string caseTag)
        {
            // 1. UI guardrail check for non-positive quantities
            if (testCase.RequestedQuantity <= 0)
            {
                Assert.IsFalse(
                    cartPage.IsDecrementButtonEnabled(testCase.ProductName),
                    $"{caseTag} UI '-' button should be disabled at Quantity=1 so user cannot decrement to {testCase.RequestedQuantity}.");
            }

            // 2. Backend API validation check: PUT /api/cart/items/{productId} with invalid quantity must fail (4xx)
            CartQuantityApiResponse apiResponse =
                cartPage.SendCartQuantityUpdateRequest(testCase.ProductId, testCase.RequestedQuantity);

            Assert.IsTrue(
                apiResponse.StatusCode >= 400 && apiResponse.StatusCode < 500,
                $"{caseTag} expected HTTP 4xx rejection from PUT /api/cart/items/{testCase.ProductId} with quantity={testCase.RequestedQuantity}, " +
                $"but received HTTP {apiResponse.StatusCode} (Body: '{apiResponse.ResponseBody}').");

            // 3. Reload /cart and verify subtotal, UI quantity, and PostgreSQL CartItems remained intact at baseline Qty=1
            cartPage.NavigateToCart();

            RenderedCartItem? preservedLine = cartPage.GetRenderedCartItems()
                .FirstOrDefault(i => string.Equals(i.Title, testCase.ProductName, StringComparison.OrdinalIgnoreCase));

            Assert.IsNotNull(preservedLine, $"{caseTag} baseline cart row disappeared after rejected update.");
            Assert.AreEqual(
                1,
                preservedLine.Quantity,
                $"{caseTag} cart quantity was corrupted to {preservedLine.Quantity} after rejected update.");

            Assert.AreEqual(
                testCase.ExpectedSubtotal,
                cartPage.GetOrderSummarySubtotal(),
                $"{caseTag} Order Summary subtotal was corrupted after rejected update.");

            List<DbCartItemRecord> dbItems = DatabaseHelper.GetPersistedCartItemsForUser(testCase.ActorEmail);
            DbCartItemRecord? dbRow = dbItems.FirstOrDefault(c => c.ProductId == testCase.ProductId);
            Assert.IsNotNull(dbRow, $"{caseTag} PostgreSQL 'CartItems' row disappeared after rejected update.");
            Assert.AreEqual(
                1,
                dbRow.Quantity,
                $"{caseTag} PostgreSQL 'CartItems' persisted invalid quantity={dbRow.Quantity}!");

            ExtentReportManager.LogInfo(
                $"{caseTag} rejected with HTTP {apiResponse.StatusCode}; UI Qty={preservedLine.Quantity}, OrderSummary=${cartPage.GetOrderSummarySubtotal():F2}, and DB Qty={dbRow.Quantity} remained intact.");
        }
    }
}