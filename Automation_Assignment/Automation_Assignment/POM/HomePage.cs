using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Automation_Assignment.POM
{
    /// <summary>
    /// Represents a single option rendered inside the Home filter-bar Category dropdown
    /// (e.g., <c>Value = "Clothing"</c>, <c>Label = "Clothing (4)"</c>, <c>OptionCount = 4</c>).
    /// </summary>
    public class CategoryDropdownOption
    {
        public string Value { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int? ParsedOptionCount { get; set; }
    }

    /// <summary>
    /// Represents the scraped category badge and title of a visible product card in the catalog grid.
    /// </summary>
    public class RenderedProductCard
    {
        public string Category { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    /// <summary>
    /// Page Object Model for the EduShop Home / Catalog page (<c>/</c>), encapsulating
    /// hero search interactions, category dropdown filtering, pagination traversal,
    /// add-to-cart actions, live product card scraping, image integrity checks, and counter synchronization.
    /// </summary>
    public class HomePage : BasePage
    {
        #region Locators

        private static readonly By HeroSearchInput =
            By.XPath("//div[contains(@class,'hero-search')]//input[@type='text']");

        private static readonly By HeroSearchButton =
            By.XPath("//div[contains(@class,'hero-search')]//button[contains(@class,'btn-primary')]");

        private static readonly By CategorySelectDropdown =
            By.XPath("//div[contains(@class,'filter-bar')]//div[contains(@class,'col-md-4')][1]//select");

        private static readonly By ProductsFoundCounter =
            By.XPath("//div[contains(@class,'filter-bar')]//div[contains(@class,'text-end')][.//i[contains(@class,'bi-grid')]]");

        private static readonly By ProductCards =
            By.XPath("//div[contains(@class,'product-card')]");

        private static readonly By ProductCardBodyText =
            By.XPath("//div[contains(@class,'product-card')]//div[contains(@class,'card-body')]");

        private static readonly By ProductCardImages =
            By.XPath("//div[contains(@class,'product-card')]//img");

        private static readonly By PaginationNextButton =
            By.XPath("//ul[contains(@class,'pagination')]//li[not(contains(@class,'disabled'))]//button[contains(@class,'page-link') and contains(normalize-space(),'Next')]");

        private static readonly By ActivePageButton =
            By.XPath("//ul[contains(@class,'pagination')]//li[contains(@class,'active')]//button[contains(@class,'page-link')]");

        private static readonly By NavbarCartLink =
            By.XPath("//app-navbar//a[@routerlink='/cart']");

        private static readonly By NavbarCartBadge =
            By.XPath("//app-navbar//a[@routerlink='/cart']//span[contains(@class,'badge')]");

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

        #region Category Filter Actions (SEL-04)

        /// <summary>
        /// Selects a category option in the filter bar by its <c>value</c> attribute
        /// (pass <c>""</c> to select <c>All Categories</c>).
        /// </summary>
        public void SelectCategoryByValue(string categoryValue)
        {
            IWebElement selectElement = CommonMethods.WaitForVisible(Driver, CategorySelectDropdown, timeoutSeconds: 5);
            var dropdown = new SelectElement(selectElement);
            dropdown.SelectByValue(categoryValue ?? string.Empty);
        }

        /// <summary>
        /// Reads all options currently rendered inside the Category filter <c>&lt;select&gt;</c>.
        /// </summary>
        public List<CategoryDropdownOption> GetCategoryDropdownOptions()
        {
            IWebElement selectElement = CommonMethods.WaitForVisible(Driver, CategorySelectDropdown, timeoutSeconds: 5);
            var dropdown = new SelectElement(selectElement);

            var options = new List<CategoryDropdownOption>();
            foreach (IWebElement opt in dropdown.Options)
            {
                string value = (opt.GetAttribute("value") ?? string.Empty).Trim();
                string label = opt.Text.Trim();
                Match countMatch = Regex.Match(label, @"\((\d+)\)\s*$");

                options.Add(new CategoryDropdownOption
                {
                    Value = value,
                    Label = label,
                    ParsedOptionCount = countMatch.Success && int.TryParse(countMatch.Value, out int parsed)
                        ? parsed
                        : null
                });
            }

            return options;
        }

        /// <summary>
        /// Waits until the filter-bar counter reflects a category selection change.
        /// </summary>
        public void WaitForCategoryFilterSettled(string previousCounterText, int expectedCount = -1)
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

                    if (expectedCount >= 0)
                    {
                        return GetDisplayedProductCardCount() == expectedCount;
                    }

                    return false;
                });
            }
            catch (WebDriverTimeoutException)
            {
                // Let explicit test assertions report exact mismatch details
            }
        }

        /// <summary>
        /// Verifies that the Category filter dropdown remains displayed and enabled.
        /// </summary>
        public bool IsCategoryDropdownResponsiveAndIntact() =>
            AreControlsResponsive(CategorySelectDropdown);

        /// <summary>
        /// Injects a synthetic <c>&lt;option&gt;</c> with <paramref name="rawCategoryValue"/> into the
        /// Category <c>&lt;select&gt;</c> element and dispatches a <c>change</c> event to probe
        /// client/server resilience against tampered category filter values.
        /// </summary>
        public void InjectAndSelectCustomCategory(string rawCategoryValue)
        {
            IWebElement selectElement = CommonMethods.WaitForVisible(Driver, CategorySelectDropdown, timeoutSeconds: 5);
            ((IJavaScriptExecutor)Driver).ExecuteScript(@"
                const sel = arguments[0];
                const val = arguments[1];
                let opt = Array.from(sel.options).find(o => o.value === val);
                if (!opt) {
                    opt = document.createElement('option');
                    opt.value = val;
                    opt.text = val;
                    sel.appendChild(opt);
                }
                sel.value = val;
                sel.dispatchEvent(new Event('change', { bubbles: true }));
            ", selectElement, rawCategoryValue ?? string.Empty);
        }

        #endregion

        #region Catalog Scraping & Verification Queries

        /// <summary>
        /// Scrapes structured <see cref="RenderedProductCard"/> items (category badge + title)
        /// for every visible product card on the current catalog page.
        /// </summary>
        public List<RenderedProductCard> GetDisplayedProductCardsInfo()
        {
            var cards = new List<RenderedProductCard>();
            try
            {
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

                    if (lines.Length >= 2)
                    {
                        cards.Add(new RenderedProductCard
                        {
                            Category = lines[0],
                            Title = lines[1]
                        });
                    }
                    else if (lines.Length == 1)
                    {
                        cards.Add(new RenderedProductCard
                        {
                            Category = string.Empty,
                            Title = lines[0]
                        });
                    }
                }
            }
            catch (StaleElementReferenceException)
            {
                // Return partial list if DOM re-rendered mid-read
            }

            return cards;
        }

        /// <summary>
        /// Collects <see cref="RenderedProductCard"/> items across ALL pagination pages for the
        /// currently active filter by clicking <c>Next</c> until the last page is reached.
        /// </summary>
        public List<RenderedProductCard> GetAllPaginatedProductCardsInfo(int maxPages = 20)
        {
            var allCards = new List<RenderedProductCard>();
            int visitedPages = 0;

            while (visitedPages < maxPages)
            {
                visitedPages++;
                allCards.AddRange(GetDisplayedProductCardsInfo());

                IWebElement? nextBtn = Driver.FindElements(PaginationNextButton)
                    .FirstOrDefault(b => b.Displayed && b.Enabled);

                if (nextBtn == null)
                {
                    break;
                }

                string previousActivePage = Driver.FindElements(ActivePageButton)
                    .FirstOrDefault()?.Text.Trim() ?? string.Empty;

                try
                {
                    nextBtn.Click();
                }
                catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
                {
                    ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", nextBtn);
                }

                var wait = CommonMethods.CreateWait(Driver, timeoutSeconds: 5);
                try
                {
                    wait.Until(drv =>
                    {
                        string currentActivePage = drv.FindElements(ActivePageButton)
                            .FirstOrDefault()?.Text.Trim() ?? string.Empty;
                        return !string.IsNullOrEmpty(currentActivePage) &&
                               !string.Equals(currentActivePage, previousActivePage, StringComparison.OrdinalIgnoreCase);
                    });
                }
                catch (WebDriverTimeoutException)
                {
                    break;
                }
            }

            return allCards;
        }

        /// <summary>
        /// Scrapes distinct, non-synthetic product titles currently displayed in the catalog grid.
        /// </summary>
        public List<string> GetLiveCatalogProductTitles()
        {
            var titles = new List<string>();
            try
            {
                CommonMethods.WaitForVisible(Driver, ProductCards, timeoutSeconds: 5);
                foreach (RenderedProductCard card in GetDisplayedProductCardsInfo())
                {
                    // Exclude synthetic test rows (e.g., test4, test5) from random positive search picks
                    if (!string.IsNullOrWhiteSpace(card.Title) &&
                        !Regex.IsMatch(card.Title, @"^test\d*$", RegexOptions.IgnoreCase))
                    {
                        titles.Add(card.Title);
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

                    bool isLoaded = js.ExecuteScript(
                        "return arguments[0].complete && typeof arguments[0].naturalWidth !== 'undefined' && arguments[0].naturalWidth > 0;",
                        img) is true;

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

        #region Add-to-Cart Actions (SEL-05)

        /// <summary>
        /// Reads the integer item count displayed in the navbar Cart badge (returns 0 when no badge is rendered).
        /// </summary>
        public int GetNavbarCartBadgeCount()
        {
            try
            {
                IWebElement? badge = Driver.FindElements(NavbarCartBadge).FirstOrDefault();
                if (badge == null)
                {
                    return 0;
                }

                string raw = badge.Text.Trim();
                return int.TryParse(raw, out int count) ? count : 0;
            }
            catch (StaleElementReferenceException)
            {
                return 0;
            }
        }

        /// <summary>
        /// Finds the product card matching <paramref name="productTitle"/> (searching by title first so
        /// paginated items are immediately visible), clicks its enabled <c>Add</c> button, and waits
        /// for the navbar cart badge count to increment.
        /// </summary>
        public void AddProductToCartByTitle(string productTitle)
        {
            SearchProduct(productTitle);
            WaitForSearchSettled("Found");

            int beforeCount = GetNavbarCartBadgeCount();
            IWebElement card = FindProductCardElementByTitle(productTitle);
            IWebElement addBtn = card.FindElement(By.XPath(".//div[contains(@class,'card-footer')]//button[contains(@class,'btn-primary')]"));

            AssertAddButtonIsEnabled(addBtn, productTitle);

            try
            {
                addBtn.Click();
            }
            catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
            {
                ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", addBtn);
            }

            var wait = CommonMethods.CreateWait(Driver, timeoutSeconds: 5);
            try
            {
                wait.Until(_ => GetNavbarCartBadgeCount() == beforeCount + 1);
            }
            catch (WebDriverTimeoutException)
            {
                // Let explicit test assertions report exact badge count mismatch
            }
        }

        /// <summary>
        /// Checks whether the <c>Add</c> button for <paramref name="productTitle"/> is enabled in the catalog UI.
        /// </summary>
        public bool IsProductAddButtonEnabled(string productTitle)
        {
            SearchProduct(productTitle);
            WaitForSearchSettled("Found");

            IWebElement card = FindProductCardElementByTitle(productTitle);
            IWebElement addBtn = card.FindElement(By.XPath(".//div[contains(@class,'card-footer')]//button[contains(@class,'btn-primary')]"));
            return addBtn.Enabled && addBtn.GetAttribute("disabled") == null;
        }

        /// <summary>
        /// Strips the <c>disabled</c> attribute from <paramref name="productTitle"/>'s <c>Add</c> button
        /// via JavaScript and clicks it to verify whether the backend enforces stock availability.
        /// </summary>
        public void ForceEnableAndClickAddByTitle(string productTitle)
        {
            SearchProduct(productTitle);
            WaitForSearchSettled("Found");

            IWebElement card = FindProductCardElementByTitle(productTitle);
            IWebElement addBtn = card.FindElement(By.XPath(".//div[contains(@class,'card-footer')]//button[contains(@class,'btn-primary')]"));

            ((IJavaScriptExecutor)Driver).ExecuteScript(@"
                arguments[0].removeAttribute('disabled');
                arguments[0].disabled = false;
                arguments[0].click();
            ", addBtn);
        }

        private IWebElement FindProductCardElementByTitle(string productTitle)
        {
            CommonMethods.WaitForVisible(Driver, ProductCards, timeoutSeconds: 5);
            foreach (IWebElement card in Driver.FindElements(ProductCards))
            {
                if (!card.Displayed)
                {
                    continue;
                }

                string[] lines = card.FindElement(By.XPath(".//div[contains(@class,'card-body')]")).Text
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrWhiteSpace(l))
                    .ToArray();

                string title = lines.Length >= 2 ? lines[1] : (lines.FirstOrDefault() ?? string.Empty);
                if (string.Equals(title, productTitle, StringComparison.OrdinalIgnoreCase))
                {
                    return card;
                }
            }

            throw new NoSuchElementException($"Product card '{productTitle}' was not found in catalog search results.");
        }

        private static void AssertAddButtonIsEnabled(IWebElement addBtn, string productTitle)
        {
            if (!addBtn.Enabled || addBtn.GetAttribute("disabled") != null)
            {
                throw new InvalidOperationException($"Add button for '{productTitle}' is disabled (product may be out of stock).");
            }
        }

        #endregion
    }
}