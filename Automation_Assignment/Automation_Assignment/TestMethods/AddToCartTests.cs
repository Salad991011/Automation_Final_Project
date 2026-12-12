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
    /// SEL-05: Data-driven Add-to-Cart verification suite that exercises single-item,
    /// discounted-item, multi-quantity, multi-product total, and out-of-stock scenarios
    /// from <c>CatalogTestData.xlsx -> CartScenarios</c> and cross-checks UI counts, line totals,
    /// Order Summary totals, and persisted PostgreSQL <c>"CartItems"</c> rows.
    /// </summary>
    [TestClass]
    public class AddToCartTests
    {
        [TestMethod]
        [TestCategory("SEL-05")]
        public void SEL05_AddProductToCartAndVerifyCountsAndPrices()
        {
            ExtentReportManager.CreateTest(
                nameof(SEL05_AddProductToCartAndVerifyCountsAndPrices),
                "Verifies CartScenarios (CART-xx) add-to-cart counts, line/order totals, out-of-stock guards, and PostgreSQL CartItems persistence.");

            string activeCaseId = nameof(SEL05_AddProductToCartAndVerifyCountsAndPrices);
            string activeCaseTag = $"[{nameof(SEL05_AddProductToCartAndVerifyCountsAndPrices)}]";

            try
            {
                // Arrange: Load authoritative active products from PostgreSQL and persist CART-xx scenarios
                List<DbProductRecord> activeDbProducts = DatabaseHelper.GetActiveProductsByCategory(null);
                Assert.IsTrue(
                    activeDbProducts.Count >= 2,
                    "Expected at least 2 active products in PostgreSQL 'Products' table for SEL-05.");

                var productLookup = activeDbProducts
                    .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(p => p.Stock).ThenByDescending(p => p.Id).First(),
                        StringComparer.OrdinalIgnoreCase);

                List<CartScenarioRecord> scenarios = CartAssistant.GenerateAndGetCartScenarios(activeDbProducts);
                Assert.IsTrue(
                    scenarios.Count > 0,
                    "Expected cart test scenarios in CatalogTestData.xlsx -> CartScenarios.");

                ExtentReportManager.LogInfo($"Loaded {scenarios.Count} CartScenarios row(s) from Excel.");

                var loginPage = new LoginPage(ManageDriver.driver);
                var homePage = new HomePage(ManageDriver.driver);
                var cartPage = new CartPage(ManageDriver.driver);
                string activeEmail = string.Empty;

                foreach (CartScenarioRecord scenario in scenarios)
                {
                    activeCaseId = scenario.EntryId;
                    activeCaseTag = $"[{scenario.EntryId} | {scenario.ActorCredentialId} | {scenario.CaseType}]";

                    ExtentReportManager.LogInfo(
                        $"Starting {activeCaseTag} -> Primary='{scenario.PrimaryProductName}' (Qty={scenario.PrimaryQuantity}), Secondary='{scenario.SecondaryProductName}' (Qty={scenario.SecondaryQuantity}), ExpectedTotal=${scenario.ExpectedTotalPrice:F2}");

                    activeEmail = TestSessionHelper.EnsureAuthenticatedActor(
                        ManageDriver.driver!,
                        loginPage,
                        activeEmail,
                        scenario.ActorEmail,
                        scenario.ActorPassword,
                        activeCaseTag);

                    // Start every scenario from a clean empty cart so counts and totals are deterministic
                    cartPage.NavigateToCart();
                    cartPage.ClearCartIfNotEmpty();

                    if (scenario.CaseType.Equals("OutOfStockAddDisabled", StringComparison.OrdinalIgnoreCase))
                    {
                        AssertOutOfStockProductCannotBeAdded(homePage, cartPage, scenario, activeCaseTag);
                        ExtentReportManager.LogPass($"{activeCaseTag} passed.");
                        continue;
                    }

                    // Step 1: Add primary product from the catalog and verify navbar badge increments
                    homePage.NavigateToHome();
                    homePage.AddProductToCartByTitle(scenario.PrimaryProductName);

                    Assert.AreEqual(
                        1,
                        homePage.GetNavbarCartBadgeCount(),
                        $"{activeCaseTag} navbar cart badge should show 1 after adding '{scenario.PrimaryProductName}'.");

                    // Step 2: If scenario requires >1 units of primary product, increment quantity on /cart
                    if (scenario.PrimaryQuantity > 1)
                    {
                        cartPage.NavigateToCart();
                        for (int q = 1; q < scenario.PrimaryQuantity; q++)
                        {
                            cartPage.IncrementProductQuantity(scenario.PrimaryProductName);
                        }

                        Assert.AreEqual(
                            scenario.PrimaryQuantity,
                            homePage.GetNavbarCartBadgeCount(),
                            $"{activeCaseTag} navbar cart badge should reflect quantity {scenario.PrimaryQuantity}.");
                    }

                    // Step 3: If scenario includes a secondary product, add it from catalog as well
                    if (!string.IsNullOrWhiteSpace(scenario.SecondaryProductName) && scenario.SecondaryQuantity > 0)
                    {
                        homePage.NavigateToHome();
                        homePage.AddProductToCartByTitle(scenario.SecondaryProductName);

                        if (scenario.SecondaryQuantity > 1)
                        {
                            cartPage.NavigateToCart();
                            for (int q = 1; q < scenario.SecondaryQuantity; q++)
                            {
                                cartPage.IncrementProductQuantity(scenario.SecondaryProductName);
                            }
                        }
                    }

                    // Step 4: Navigate to /cart and verify item counts, line prices, grand total, and DB state
                    cartPage.NavigateToCart();
                    AssertCartContentsAndTotalsMatchDatabase(
                        homePage,
                        cartPage,
                        scenario,
                        productLookup,
                        activeCaseTag);

                    // Leave cart clean after each scenario
                    cartPage.ClearCartIfNotEmpty();
                    ExtentReportManager.LogPass($"{activeCaseTag} passed.");
                }

                // Ensure clean logout so no active session leaks into subsequent test suites
                loginPage.LogoutIfPresent();
                ExtentReportManager.LogPass("SEL-05 completed all CartScenarios successfully.");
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

        private static void AssertOutOfStockProductCannotBeAdded(
            HomePage homePage,
            CartPage cartPage,
            CartScenarioRecord scenario,
            string caseTag)
        {
            homePage.NavigateToHome();
            bool isAddEnabled = homePage.IsProductAddButtonEnabled(scenario.PrimaryProductName);

            Assert.IsFalse(
                isAddEnabled,
                $"{caseTag} expected Add button to be disabled for out-of-stock product '{scenario.PrimaryProductName}', but it was enabled.");

            Assert.AreEqual(
                0,
                homePage.GetNavbarCartBadgeCount(),
                $"{caseTag} navbar cart badge must remain 0 when out-of-stock product '{scenario.PrimaryProductName}' cannot be added.");

            cartPage.NavigateToCart();
            Assert.AreEqual(
                0,
                cartPage.GetRenderedCartItems().Count,
                $"{caseTag} cart must contain 0 items.");

            ExtentReportManager.LogInfo(
                $"{caseTag} confirmed out-of-stock product '{scenario.PrimaryProductName}' has Add disabled, badge=0, and cart rows=0.");
        }

        private static void AssertCartContentsAndTotalsMatchDatabase(
            HomePage homePage,
            CartPage cartPage,
            CartScenarioRecord scenario,
            IReadOnlyDictionary<string, DbProductRecord> productLookup,
            string caseTag)
        {
            var expectedLines = new Dictionary<string, (int Qty, DbProductRecord DbProduct)>(StringComparer.OrdinalIgnoreCase);

            Assert.IsTrue(
                productLookup.TryGetValue(scenario.PrimaryProductName, out DbProductRecord? primaryDb),
                $"{caseTag} primary product '{scenario.PrimaryProductName}' not found in active DB catalog.");
            expectedLines[scenario.PrimaryProductName] = (scenario.PrimaryQuantity, primaryDb);

            if (!string.IsNullOrWhiteSpace(scenario.SecondaryProductName) && scenario.SecondaryQuantity > 0)
            {
                Assert.IsTrue(
                    productLookup.TryGetValue(scenario.SecondaryProductName, out DbProductRecord? secondaryDb),
                    $"{caseTag} secondary product '{scenario.SecondaryProductName}' not found in active DB catalog.");
                expectedLines[scenario.SecondaryProductName] = (scenario.SecondaryQuantity, secondaryDb);
            }

            int expectedTotalUnits = expectedLines.Values.Sum(x => x.Qty);

            // 1. Verify Cart Item Counts (Navbar badge, distinct rows on /cart, Order Summary Items (N))
            List<RenderedCartItem> uiItems = cartPage.GetRenderedCartItems();
            Assert.AreEqual(
                expectedLines.Count,
                uiItems.Count,
                $"{caseTag} distinct cart line-item count mismatch on /cart.");

            Assert.AreEqual(
                expectedTotalUnits,
                homePage.GetNavbarCartBadgeCount(),
                $"{caseTag} navbar cart badge count mismatch.");

            Assert.AreEqual(
                expectedTotalUnits,
                cartPage.GetOrderSummaryItemsCount(),
                $"{caseTag} Order Summary 'Items (N)' count mismatch.");

            // 2. Verify Each Product's Line Price & Quantity
            decimal computedUiLineSum = 0m;
            foreach (var entry in expectedLines)
            {
                string expectedName = entry.Key;
                int expectedQty = entry.Value.Qty;
                DbProductRecord dbProd = entry.Value.DbProduct;

                RenderedCartItem? uiLine = uiItems.FirstOrDefault(i =>
                    string.Equals(i.Title, expectedName, StringComparison.OrdinalIgnoreCase));

                Assert.IsNotNull(
                    uiLine,
                    $"{caseTag} expected product '{expectedName}' to be rendered in /cart.");

                Assert.AreEqual(
                    expectedQty,
                    uiLine.Quantity,
                    $"{caseTag} quantity mismatch for '{expectedName}'.");

                decimal expectedLinePrice = dbProd.ComputeExpectedLineTotal(expectedQty);
                Assert.AreEqual(
                    expectedLinePrice,
                    uiLine.LineTotalPrice,
                    $"{caseTag} line price mismatch for '{expectedName}' (Qty={expectedQty}, Unit=${dbProd.Price:F2}, Discount={dbProd.DiscountPercentage:F0}%).");

                computedUiLineSum += uiLine.LineTotalPrice;
            }

            // 3. Verify Total Cart Price (Subtotal, Grand Total, Sum of UI Lines, and Excel ExpectedTotalPrice)
            decimal summarySubtotal = cartPage.GetOrderSummarySubtotal();
            decimal summaryTotal = cartPage.GetOrderSummaryTotal();

            Assert.AreEqual(
                computedUiLineSum,
                summarySubtotal,
                $"{caseTag} Order Summary subtotal (${summarySubtotal:F2}) does not equal sum of line prices (${computedUiLineSum:F2}).");

            Assert.AreEqual(
                scenario.ExpectedTotalPrice,
                summaryTotal,
                $"{caseTag} Order Summary grand total (${summaryTotal:F2}) does not match expected total (${scenario.ExpectedTotalPrice:F2}).");

            // 4. Cross-check Persisted PostgreSQL CartItems State
            List<DbCartItemRecord> dbCartItems = DatabaseHelper.GetPersistedCartItemsForUser(scenario.ActorEmail);
            Assert.AreEqual(
                expectedLines.Count,
                dbCartItems.Count,
                $"{caseTag} PostgreSQL 'CartItems' row count mismatch for '{scenario.ActorEmail}'.");

            foreach (var entry in expectedLines)
            {
                DbCartItemRecord? dbLine = dbCartItems.FirstOrDefault(c =>
                    string.Equals(c.ProductName, entry.Key, StringComparison.OrdinalIgnoreCase));

                Assert.IsNotNull(
                    dbLine,
                    $"{caseTag} product '{entry.Key}' was not persisted to PostgreSQL 'CartItems'.");

                Assert.AreEqual(
                    entry.Value.Qty,
                    dbLine.Quantity,
                    $"{caseTag} PostgreSQL 'CartItems' quantity mismatch for '{entry.Key}'.");
            }

            ExtentReportManager.LogInfo(
                $"{caseTag} verified Units={expectedTotalUnits}, Subtotal=${summarySubtotal:F2}, Total=${summaryTotal:F2}, and {dbCartItems.Count} DB CartItems row(s).");
        }
    }
}