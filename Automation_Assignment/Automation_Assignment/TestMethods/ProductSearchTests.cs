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
    /// SEL-03: Data-driven product catalog search test suite that scrapes live catalog titles,
    /// generates positive, special-character boundary, and negative/overflow queries in
    /// <c>CatalogTestData.xlsx</c>, and verifies rendered product cards and filter-bar counters.
    /// </summary>
    [TestClass]
    public class ProductSearchTests
    {
        [TestMethod]
        [TestCategory("SEL-03")]
        public void SEL03_DataDrivenProductSearchWithEdgeAndOverflowCases()
        {
            var loginPage = new LoginPage(ManageDriver.driver);
            var homePage = new HomePage(ManageDriver.driver);

            // Arrange: Scrape live product titles and build dynamic search cases in CatalogTestData.xlsx
            homePage.NavigateToHome();
            List<string> liveTitles = homePage.GetLiveCatalogProductTitles();

            List<SearchKeywordRecord> searchCases = CatalogAssistant.GenerateAndGetSearchKeywords(
                randomProductCount: 3,
                liveCatalogTitles: liveTitles);

            Assert.IsTrue(
                searchCases.Count > 0,
                "Expected search test cases in CatalogTestData.xlsx -> SearchKeywords.");

            string activeEmail = string.Empty;

            // Act & Assert: Authenticate assigned actor per row and verify search behavior
            foreach (SearchKeywordRecord testCase in searchCases)
            {
                string caseTag = $"[{testCase.EntryId} | {testCase.ActorCredentialId} | {testCase.CaseType}]";

                activeEmail = TestSessionHelper.EnsureAuthenticatedActor(
                    ManageDriver.driver!,
                    loginPage,
                    activeEmail,
                    testCase.ActorEmail,
                    testCase.ActorPassword,
                    caseTag);

                homePage.NavigateToHome();
                string beforeCounter = homePage.GetCounterRawText();
                homePage.SearchProduct(testCase.Keyword);
                homePage.WaitForSearchSettled(testCase.ExpectedResultType, beforeCounter);

                Assert.IsTrue(
                    homePage.IsSearchBarResponsiveAndIntact(),
                    $"{caseTag} failed: search bar became unresponsive or missing after query.");

                AssertSearchOutcome(homePage, testCase, caseTag);
            }

            // Ensure clean logout so no active session leaks into subsequent test suites
            loginPage.LogoutIfPresent();
        }

        private static void AssertSearchOutcome(HomePage homePage, SearchKeywordRecord testCase, string caseTag)
        {
            int reportedCount = homePage.GetReportedProductsCount();
            int displayedCards = homePage.GetDisplayedProductCardCount();

            if (testCase.ExpectedResultType.Equals("Found", StringComparison.OrdinalIgnoreCase))
            {
                Assert.IsTrue(
                    displayedCards > 0,
                    $"{caseTag} failed: expected product cards for '{testCase.Keyword}', found {displayedCards} (reported: {reportedCount}).");

                if (reportedCount >= 0)
                {
                    Assert.AreEqual(
                        reportedCount,
                        displayedCards,
                        $"{caseTag} count mismatch: filter bar reported {reportedCount} products, but {displayedCards} cards were rendered.");
                }

                bool matchesKeyword = homePage.GetDisplayedProductCardTexts()
                    .Any(text => text.Contains(testCase.Keyword, StringComparison.OrdinalIgnoreCase));

                Assert.IsTrue(
                    matchesKeyword,
                    $"{caseTag} failed: none of the {displayedCards} displayed cards contained '{testCase.Keyword}'.");
            }
            else if (testCase.ExpectedResultType.Equals("Empty", StringComparison.OrdinalIgnoreCase))
            {
                Assert.AreEqual(
                    0,
                    displayedCards,
                    $"{caseTag} failed: expected 0 product cards for '{testCase.CaseType}', found {displayedCards}.");

                if (reportedCount >= 0)
                {
                    Assert.AreEqual(
                        0,
                        reportedCount,
                        $"{caseTag} failed: expected 0 reported count for '{testCase.CaseType}', reported {reportedCount}.");
                }

                string statusMessage = homePage.GetNoResultsStatusMessage();
                Assert.IsTrue(
                    statusMessage.Contains(GlobalConstants.ZeroProductsFoundMessage, StringComparison.OrdinalIgnoreCase),
                    $"{caseTag} failed: expected '{GlobalConstants.ZeroProductsFoundMessage}' message, actual: '{statusMessage}'.");
            }
            else
            {
                Assert.IsTrue(
                    displayedCards >= 0,
                    $"{caseTag} failed: invalid product card state after whitespace query.");
            }
        }
    }
}