using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    public class HomePage
    {
        private readonly IWebDriver _driver;

        // Hero Search Bar
        private static readonly By HeroSearchInput =
            By.XPath("//div[contains(@class,'hero-search')]//input[@type='text']");

        private static readonly By HeroSearchButton =
            By.XPath("//div[contains(@class,'hero-search')]//button[contains(@class,'btn-primary')]");

        // Filter Bar & Results Counter ("45 products found" / "0 products found")
        private static readonly By ProductsFoundCounter =
            By.XPath("//div[contains(@class,'filter-bar')]//div[contains(@class,'text-end')][.//i[contains(@class,'bi-grid')]]");

        // Product Cards & Images
        private static readonly By ProductCards =
            By.XPath("//div[contains(@class,'product-card')]");

        private static readonly By ProductCardBodyText =
            By.XPath("//div[contains(@class,'product-card')]//div[contains(@class,'card-body')]");

        private static readonly By ProductCardImages =
            By.XPath("//div[contains(@class,'product-card')]//img");

        public HomePage(IWebDriver? driver)
        {
            _driver = driver ?? throw new ArgumentNullException(nameof(driver));
        }

        public void NavigateToHome(string homeUrl)
        {
            _driver.Navigate().GoToUrl(homeUrl);
            CommonMethods.WaitForVisible(_driver, HeroSearchInput);
        }

        public void SearchProduct(string keyword)
        {
            IWebElement searchBox = CommonMethods.WaitForVisible(_driver, HeroSearchInput);
            searchBox.Click();
            searchBox.Clear();

            if (!string.IsNullOrEmpty(keyword))
            {
                searchBox.SendKeys(keyword);
            }

            IWebElement searchBtn = CommonMethods.WaitForClickable(_driver, HeroSearchButton);
            searchBtn.Click();
        }

        public List<string> GetLiveCatalogProductTitles()
        {
            var titles = new List<string>();
            try
            {
                CommonMethods.WaitForVisible(_driver, ProductCards, timeoutSeconds: 5);
                foreach (IWebElement cardBody in _driver.FindElements(ProductCardBodyText))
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

                    // Line 0 is the category pill; line 1 is the product title
                    string candidate = lines.Length >= 2 ? lines[1] : (lines.Length == 1 ? lines[0] : string.Empty);

                    // Exclude synthetic test4/test5/test6 rows from random search selection
                    if (!string.IsNullOrWhiteSpace(candidate) &&
                        !Regex.IsMatch(candidate, @"^test\d*$", RegexOptions.IgnoreCase))
                    {
                        titles.Add(candidate);
                    }
                }
            }
            catch
            {
                // Return whatever titles were collected
            }

            return titles
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public List<string> GetBrokenProductImageSources()
        {
            var brokenSources = new List<string>();
            try
            {
                CommonMethods.WaitForVisible(_driver, ProductCards, timeoutSeconds: 5);
                var js = (IJavaScriptExecutor)_driver;

                foreach (IWebElement img in _driver.FindElements(ProductCardImages))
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

        public string GetCounterRawText()
        {
            try
            {
                return _driver.FindElements(ProductsFoundCounter)
                    .FirstOrDefault()?.Text.Trim() ?? string.Empty;
            }
            catch (StaleElementReferenceException)
            {
                return string.Empty;
            }
        }

        public string GetNoResultsStatusMessage()
        {
            try
            {
                return CommonMethods.WaitForVisible(_driver, ProductsFoundCounter, timeoutSeconds: 5).Text.Trim();
            }
            catch (WebDriverTimeoutException)
            {
                return string.Empty;
            }
        }

        public void WaitForSearchSettled(string expectedResultType, string previousCounterText = "")
        {
            var wait = CommonMethods.CreateWait(_driver, timeoutSeconds: 5);
            try
            {
                wait.Until(drv =>
                {
                    string currentCounter;
                    try
                    {
                        currentCounter = drv.FindElements(ProductsFoundCounter)
                            .FirstOrDefault()?.Text.Trim() ?? string.Empty;
                    }
                    catch (StaleElementReferenceException)
                    {
                        return false;
                    }

                    if (!string.IsNullOrEmpty(previousCounterText) &&
                        !string.Equals(currentCounter, previousCounterText, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    var cards = drv.FindElements(ProductCards);
                    return expectedResultType.Equals("Empty", StringComparison.OrdinalIgnoreCase)
                        ? cards.Count == 0
                        : cards.Count > 0 && !string.Equals(currentCounter, "45 products found", StringComparison.OrdinalIgnoreCase);
                });
            }
            catch (WebDriverTimeoutException)
            {
                // Let explicit test assertions report exact mismatch details
            }
        }

        public int GetReportedProductsCount()
        {
            try
            {
                string text = CommonMethods.WaitForVisible(_driver, ProductsFoundCounter, timeoutSeconds: 5).Text.Trim();
                Match match = Regex.Match(text, @"\d+");
                return match.Success && int.TryParse(match.Value, out int count) ? count : -1;
            }
            catch (WebDriverTimeoutException)
            {
                return -1;
            }
        }

        public int GetDisplayedProductCardCount()
        {
            try
            {
                return _driver.FindElements(ProductCards).Count(c => c.Displayed);
            }
            catch (StaleElementReferenceException)
            {
                return _driver.FindElements(ProductCards).Count;
            }
        }

        public List<string> GetDisplayedProductCardTexts()
        {
            try
            {
                return _driver.FindElements(ProductCardBodyText)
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

        public bool IsSearchBarResponsiveAndIntact()
        {
            try
            {
                IWebElement input = _driver.FindElement(HeroSearchInput);
                IWebElement button = _driver.FindElement(HeroSearchButton);
                return input.Displayed && input.Enabled && button.Displayed && button.Enabled;
            }
            catch
            {
                return false;
            }
        }
    }
}