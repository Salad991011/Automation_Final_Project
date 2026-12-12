using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    /// <summary>
    /// Page Object Model for the EduShop Home / Catalog page (<c>/</c>), encapsulating
    /// hero search interactions, live product card scraping, image integrity checks,
    /// and results counter synchronization.
    /// </summary>
    public class HomePage : BasePage
    {
        #region Locators

        private static readonly By HeroSearchInput =
            By.XPath("//div[contains(@class,'hero-search')]//input[@type='text']");

        private static readonly By HeroSearchButton =
            By.XPath("//div[contains(@class,'hero-search')]//button[contains(@class,'btn-primary')]");

        private static readonly By ProductsFoundCounter =
            By.XPath("//div[contains(@class,'filter-bar')]//div[contains(@class,'text-end')][.//i[contains(@class,'bi-grid')]]");

        private static readonly By ProductCards =
            By.XPath("//div[contains(@class,'product-card')]");

        private static readonly By ProductCardBodyText =
            By.XPath("//div[contains(@class,'product-card')]//div[contains(@class,'card-body')]");

        private static readonly By ProductCardImages =
            By.XPath("//div[contains(@class,'product-card')]//img");

        #endregion

        public HomePage(IWebDriver? driver = null) : base(driver) { }

        #region Navigation & Search Actions

        /// <summary>
        /// Navigates to the home catalog URL and waits for the hero search bar to render.
        /// </summary>
        public void NavigateToHome(string homeUrl = "") =>
            NavigateAndWait(
                string.IsNullOrWhiteSpace(homeUrl) ? GlobalConstants.HomePageUrl : homeUrl,
                HeroSearchInput);

        /// <summary>
        /// Enters <paramref name="keyword"/> into the hero search box and clicks the Search button.
        /// </summary>
        public void SearchProduct(string keyword)
        {
            EnterText(HeroSearchInput, keyword);
            Click(HeroSearchButton);
        }

        /// <summary>
        /// Waits until the catalog grid or results counter reflects the outcome of a search query.
        /// </summary>
        public void WaitForSearchSettled(string expectedResultType, string previousCounterText = "")
        {
            var wait = CommonMethods.CreateWait(Driver, timeoutSeconds: 5);
            try
            {
                wait.Until(drv =>
                {
                    string currentCounter = GetCounterRawText();

                    if (!string.IsNullOrEmpty(previousCounterText) &&
                        !string.Equals(currentCounter, previousCounterText, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    int cardCount = drv.FindElements(ProductCards).Count;
                    return expectedResultType.Equals("Empty", StringComparison.OrdinalIgnoreCase)
                        ? cardCount == 0
                        : cardCount > 0;
                });
            }
            catch (WebDriverTimeoutException)
            {
                // Let explicit test assertions report exact mismatch details
            }
        }

        #endregion

        #region Catalog Scraping & Verification Queries

        /// <summary>
        /// Scrapes distinct, non-synthetic product titles currently displayed in the catalog grid.
        /// </summary>
        public List<string> GetLiveCatalogProductTitles()
        {
            var titles = new List<string>();
            try
            {
                CommonMethods.WaitForVisible(Driver, ProductCards, timeoutSeconds: 5);
                foreach (IWebElement cardBody in Driver.FindElements(ProductCardBodyText))
                {
                    if (!cardBody.Displayed)
                    {
                        continue;
                    }

                    string[] lines = cardBody.Text
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(l => l.Trim())
                        .Where(l => !string.IsNullOrWhiteSpace(l))
                        .ToArray();

                    // Line 0 is the category badge; line 1 is the product title
                    string candidate = lines.Length >= 2 ? lines[1] : (lines.Length == 1 ? lines[0] : string.Empty);

                    // Exclude synthetic test rows (e.g., test4, test5) from random positive search picks
                    if (!string.IsNullOrWhiteSpace(candidate) &&
                        !Regex.IsMatch(candidate, @"^test\d*$", RegexOptions.IgnoreCase))
                    {
                        titles.Add(candidate);
                    }
                }
            }
            catch
            {
                // Return whatever titles were collected before any DOM update
            }

            return titles
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Inspects every visible product card <c>&lt;img&gt;</c> via JavaScript <c>naturalWidth</c>
        /// and returns descriptions of any broken or unloaded thumbnails.
        /// </summary>
        public List<string> GetBrokenProductImageSources()
        {
            var brokenSources = new List<string>();
            try
            {
                CommonMethods.WaitForVisible(Driver, ProductCards, timeoutSeconds: 5);
                var js = (IJavaScriptExecutor)Driver;

                foreach (IWebElement img in Driver.FindElements(ProductCardImages))
                {
                    if (!img.Displayed)
                    {
                        continue;
                    }

                    bool isLoaded = (bool)js.ExecuteScript(
                        "return arguments[0].complete && typeof arguments[0].naturalWidth !== 'undefined' && arguments[0].naturalWidth > 0;",
                        img);

                    if (!isLoaded)
                    {
                        string alt = img.GetAttribute("alt") ?? "(no alt)";
                        string src = img.GetAttribute("src") ?? "(missing src)";
                        brokenSources.Add($"{alt} -> {src}");
                    }
                }
            }
            catch
            {
                // Return whatever broken image entries were collected
            }

            return brokenSources;
        }

        /// <summary>
        /// Immediately reads the raw filter-bar counter text (e.g., <c>"45 products found"</c>)
        /// without waiting, handling transient stale element references gracefully.
        /// </summary>
        public string GetCounterRawText()
        {
            try
            {
                return Driver.FindElements(ProductsFoundCounter)
                    .FirstOrDefault()?.Text.Trim() ?? string.Empty;
            }
            catch (StaleElementReferenceException)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Waits for the filter-bar counter element and returns its trimmed text.
        /// </summary>
        public string GetNoResultsStatusMessage() => GetText(ProductsFoundCounter, timeoutSeconds: 5);

        /// <summary>
        /// Parses the integer count from the filter-bar status text (or returns -1 if unreadable).
        /// </summary>
        public int GetReportedProductsCount()
        {
            string text = GetNoResultsStatusMessage();
            Match match = Regex.Match(text, @"\d+");
            return match.Success && int.TryParse(match.Value, out int count) ? count : -1;
        }

        /// <summary>
        /// Counts visible product cards currently rendered in the catalog grid.
        /// </summary>
        public int GetDisplayedProductCardCount()
        {
            try
            {
                return Driver.FindElements(ProductCards).Count(c => c.Displayed);
            }
            catch (StaleElementReferenceException)
            {
                return Driver.FindElements(ProductCards).Count;
            }
        }

        /// <summary>
        /// Returns the full visible text of each rendered product card body (category, title, price).
        /// </summary>
        public List<string> GetDisplayedProductCardTexts()
        {
            try
            {
                return Driver.FindElements(ProductCardBodyText)
                    .Where(el => el.Displayed)
                    .Select(el => el.Text.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .ToList();
            }
            catch (StaleElementReferenceException)
            {
                return new List<string>();
            }
        }

        /// <summary>
        /// Verifies that the hero search input and search button remain displayed and enabled.
        /// </summary>
        public bool IsSearchBarResponsiveAndIntact() =>
            AreControlsResponsive(HeroSearchInput, HeroSearchButton);

        #endregion
    }
}