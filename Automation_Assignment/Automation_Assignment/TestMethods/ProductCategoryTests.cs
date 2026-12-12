using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// SEL-04: Data-driven product category verification suite that cross-checks the UI
    /// Category dropdown options, rendered product card category badges, and paginated product
    /// titles/counts directly against authoritative PostgreSQL database records.
    /// </summary>
    [TestClass]
    public class ProductCategoryTests
    {
        [TestMethod]
        [TestCategory("SEL-04")]
        public void SEL04_VerifyProductCategoriesAndCompareAgainstDatabase()
        {
            ExtentReportManager.CreateTest(
                nameof(SEL04_VerifyProductCategoriesAndCompareAgainstDatabase),
                "Verifies CategoryFilters (CAT-xx) dropdown parity, category badges, pagination counts, and PostgreSQL product sets.");

            string activeCaseId = nameof(SEL04_VerifyProductCategoriesAndCompareAgainstDatabase);
            string activeCaseTag = $"[{nameof(SEL04_VerifyProductCategoriesAndCompareAgainstDatabase)}]";

            try
            {
                // Arrange: Query authoritative active categories from PostgreSQL and persist CAT-xx cases
                List<DbCategorySummary> dbCategories = DatabaseHelper.GetActiveCategoriesWithCounts();
                Assert.IsTrue(
                    dbCategories.Count > 0,
                    "Expected at least one active category in PostgreSQL 'Categories' table.");

                List<CategoryFilterRecord> categoryCases = CatalogAssistant.GenerateAndGetCategoryCases(dbCategories);
                Assert.IsTrue(
                    categoryCases.Count > 0,
                    "Expected category test cases in CatalogTestData.xlsx -> CategoryFilters.");

                ExtentReportManager.LogInfo(
                    $"Loaded {categoryCases.Count} CategoryFilters row(s) across {dbCategories.Count} active DB category(ies).");

                var loginPage = new LoginPage(ManageDriver.driver);
                var homePage = new HomePage(ManageDriver.driver);
                string activeEmail = string.Empty;

                // Step 1: Verify UI Category dropdown options & counts match PostgreSQL before filtering
                activeCaseId = "DropdownParity";
                activeCaseTag = "[SEL-04 | DropdownParity]";

                CategoryFilterRecord initialActor = categoryCases.First();
                activeEmail = TestSessionHelper.EnsureAuthenticatedActor(
                    ManageDriver.driver!,
                    loginPage,
                    activeEmail,
                    initialActor.ActorEmail,
                    initialActor.ActorPassword,
                    activeCaseTag);

                homePage.NavigateToHome();
                AssertDropdownOptionsMatchDatabase(homePage, dbCategories);
                ExtentReportManager.LogPass($"{activeCaseTag} verified dropdown options and counts match PostgreSQL.");

                // Step 2: Execute each category filter row and compare displayed products against PostgreSQL
                foreach (CategoryFilterRecord testCase in categoryCases)
                {
                    activeCaseId = testCase.EntryId;
                    activeCaseTag = $"[{testCase.EntryId} | {testCase.ActorCredentialId} | {testCase.CaseType}]";

                    ExtentReportManager.LogInfo(
                        $"Starting {activeCaseTag} -> Category='{testCase.CategoryValue}', ExpectedDbCount={testCase.ExpectedDbProductCount}");

                    activeEmail = TestSessionHelper.EnsureAuthenticatedActor(
                        ManageDriver.driver!,
                        loginPage,
                        activeEmail,
                        testCase.ActorEmail,
                        testCase.ActorPassword,
                        activeCaseTag);

                    homePage.NavigateToHome();

                    // If testing AllCategoriesReset, select a specific category first so the reset transition is exercised
                    if (testCase.CaseType.Equals("AllCategoriesReset", StringComparison.OrdinalIgnoreCase))
                    {
                        homePage.SelectCategoryByValue(dbCategories.First().Name);
                        homePage.WaitForCategoryFilterSettled(string.Empty, dbCategories.First().ActiveProductCount);
                    }

                    string beforeCounter = homePage.GetCounterRawText();
                    homePage.SelectCategoryByValue(testCase.CategoryValue);
                    homePage.WaitForCategoryFilterSettled(beforeCounter, testCase.ExpectedDbProductCount);

                    Assert.IsTrue(
                        homePage.IsCategoryDropdownResponsiveAndIntact(),
                        $"{activeCaseTag} failed: Category dropdown became unresponsive after selecting '{testCase.CategoryValue}'.");

                    AssertCategoryResultsMatchDatabase(homePage, testCase, activeCaseTag);
                    ExtentReportManager.LogPass($"{activeCaseTag} passed.");
                }

                // Ensure clean logout so no active session leaks into subsequent test suites
                loginPage.LogoutIfPresent();
                ExtentReportManager.LogPass("SEL-04 completed all CategoryFilters scenarios successfully.");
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

        private static void AssertDropdownOptionsMatchDatabase(
            HomePage homePage,
            IReadOnlyList<DbCategorySummary> dbCategories)
        {
            List<CategoryDropdownOption> uiOptions = homePage.GetCategoryDropdownOptions()
                .Where(o => !string.IsNullOrWhiteSpace(o.Value))
                .ToList();

            Assert.AreEqual(
                dbCategories.Count,
                uiOptions.Count,
                $"Category dropdown option count mismatch. DB active categories ({dbCategories.Count}): " +
                $"[{string.Join(", ", dbCategories.Select(c => c.Name))}] vs UI options ({uiOptions.Count}): " +
                $"[{string.Join(", ", uiOptions.Select(o => o.Value))}].");

            foreach (DbCategorySummary dbCat in dbCategories)
            {
                CategoryDropdownOption? matchingOpt = uiOptions.FirstOrDefault(o =>
                    string.Equals(o.Value, dbCat.Name, StringComparison.OrdinalIgnoreCase));

                Assert.IsNotNull(
                    matchingOpt,
                    $"Active DB category '{dbCat.Name}' was missing from the UI Category dropdown.");

                if (matchingOpt.ParsedOptionCount.HasValue)
                {
                    Assert.AreEqual(
                        dbCat.ActiveProductCount,
                        matchingOpt.ParsedOptionCount.Value,
                        $"Dropdown label count mismatch for '{dbCat.Name}': UI label '{matchingOpt.Label}' vs DB active count {dbCat.ActiveProductCount}.");
                }
            }

            ExtentReportManager.LogInfo(
                $"Dropdown parity verified for categories: {string.Join(", ", dbCategories.Select(c => $"{c.Name} ({c.ActiveProductCount})"))}");
        }

        private static void AssertCategoryResultsMatchDatabase(
            HomePage homePage,
            CategoryFilterRecord testCase,
            string caseTag)
        {
            bool isSingleCategory = testCase.CaseType.Equals("SingleCategoryFilter", StringComparison.OrdinalIgnoreCase);

            List<DbProductRecord> expectedDbProducts = DatabaseHelper.GetActiveProductsByCategory(
                isSingleCategory ? testCase.CategoryValue : null);

            // Traverse all pagination pages so categories with >12 products (e.g., Micro-Electronics = 21) are fully collected
            List<RenderedProductCard> displayedCards = homePage.GetAllPaginatedProductCardsInfo();
            int reportedCounter = homePage.GetReportedProductsCount();

            if (reportedCounter >= 0)
            {
                Assert.AreEqual(
                    reportedCounter,
                    displayedCards.Count,
                    $"{caseTag} pagination/counter mismatch: UI header reported {reportedCounter} products found, " +
                    $"but paginating across all pages collected {displayedCards.Count} card(s).");
            }

            if (isSingleCategory)
            {
                // 1. Verify total paginated card count matches exact active product count in PostgreSQL
                Assert.AreEqual(
                    expectedDbProducts.Count,
                    displayedCards.Count,
                    $"{caseTag} product count mismatch for category '{testCase.CategoryValue}': " +
                    $"PostgreSQL returned {expectedDbProducts.Count} active product(s), but UI rendered {displayedCards.Count} card(s).");

                // 2. Verify EVERY displayed card belongs strictly to the selected category
                List<RenderedProductCard> foreignCards = displayedCards
                    .Where(c => !string.Equals(c.Category, testCase.CategoryValue, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                Assert.AreEqual(
                    0,
                    foreignCards.Count,
                    $"{caseTag} category leak: expected only '{testCase.CategoryValue}' cards, but found: " +
                    string.Join(", ", foreignCards.Select(c => $"'{c.Title}' [{c.Category}]")));

                // 3. Compare exact product title sets between UI and PostgreSQL
                var expectedTitles = expectedDbProducts
                    .Select(p => p.Name.Trim())
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var actualTitles = displayedCards
                    .Select(c => c.Title.Trim())
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                CollectionAssert.AreEqual(
                    expectedTitles,
                    actualTitles,
                    StringComparer.OrdinalIgnoreCase,
                    $"{caseTag} product set mismatch against PostgreSQL for '{testCase.CategoryValue}'.\n" +
                    $"Expected (DB): [{string.Join(", ", expectedTitles)}]\n" +
                    $"Actual   (UI): [{string.Join(", ", actualTitles)}]");
            }
            else
            {
                // AllCategoriesReset: verify full catalog is restored and contains all active DB products
                Assert.IsTrue(
                    displayedCards.Count >= expectedDbProducts.Count,
                    $"{caseTag} reset failed: expected at least {expectedDbProducts.Count} active DB products after resetting to 'All Categories', found {displayedCards.Count}.");

                var actualTitleSet = new HashSet<string>(
                    displayedCards.Select(c => c.Title.Trim()),
                    StringComparer.OrdinalIgnoreCase);

                List<string> missingDbProducts = expectedDbProducts
                    .Select(p => p.Name.Trim())
                    .Where(name => !actualTitleSet.Contains(name))
                    .ToList();

                Assert.AreEqual(
                    0,
                    missingDbProducts.Count,
                    $"{caseTag} missing active DB products after 'All Categories' reset: {string.Join(", ", missingDbProducts)}");
            }

            ExtentReportManager.LogInfo(
                $"{caseTag} verified UI cards={displayedCards.Count}, DB active products={expectedDbProducts.Count}, Counter={reportedCounter}.");
        }
    }
}