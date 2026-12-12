using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    /// <summary>
    /// Represents a single rendered line item inside <c>&lt;app-cart&gt;</c> (<c>/cart</c>).
    /// </summary>
    public class RenderedCartItem
    {
        public string Title { get; set; } = string.Empty;
        public decimal ListedUnitPrice { get; set; }
        public int DiscountPercent { get; set; }
        public int Quantity { get; set; }
        public decimal LineTotalPrice { get; set; }
    }

    /// <summary>
    /// Result returned by <see cref="CartPage.SendCartQuantityUpdateRequest"/> when probing
    /// <c>PUT /api/cart/items/{productId}</c> with arbitrary boundary or invalid quantities.
    /// </summary>
    public class CartQuantityApiResponse
    {
        public int StatusCode { get; set; }
        public string ResponseBody { get; set; } = string.Empty;
    }

    /// <summary>
    /// Page Object Model for the EduShop Shopping Cart page (<c>/cart</c>), encapsulating
    /// line-item scraping, quantity updates, item removal / cart clearing, boundary probe helpers,
    /// and Order Summary totals.
    /// </summary>
    public class CartPage : BasePage
    {
        #region Locators

        private static readonly By CartPageHeader =
            By.XPath("//app-cart//h2[contains(@class,'page-header')]");

        private static readonly By CartItemRows =
            By.XPath("//app-cart//div[contains(@class,'col-md-8')]//div[contains(@class,'card-body')]/div[contains(@class,'border-bottom')]");

        private static readonly By ClearCartButton =
            By.XPath("//app-cart//div[contains(@class,'card-footer')]//button[contains(normalize-space(),'Clear Cart')]");

        private static readonly By SummaryItemsRow =
            By.XPath("//app-cart//div[contains(@class,'col-md-4')]//div[contains(@class,'card')]//div[contains(@class,'d-flex')][1]");

        private static readonly By SummaryTotalAmount =
            By.XPath("//app-cart//div[contains(@class,'col-md-4')]//div[contains(@class,'card')]//div[contains(@class,'fw-bold') and contains(@class,'fs-5')]//span[last()]");

        #endregion

        public CartPage(IWebDriver? driver = null) : base(driver) { }

        #region Navigation & Cart Mutations

        /// <summary>
        /// Navigates directly to <c>/cart</c> and waits for the Shopping Cart header to render.
        /// </summary>
        public void NavigateToCart(string cartUrl = "") =>
            NavigateAndWait(
                string.IsNullOrWhiteSpace(cartUrl) ? GlobalConstants.CartPageUrl : cartUrl,
                CartPageHeader);

        /// <summary>
        /// Clicks the <c>+</c> quantity button for the cart row matching <paramref name="productTitle"/>
        /// and waits for the row's quantity and line total to settle.
        /// </summary>
        public void IncrementProductQuantity(string productTitle)
        {
            IWebElement row = FindCartRowByProductTitle(productTitle);
            IWebElement qtySpan = row.FindElement(By.XPath(".//div[contains(@class,'gap-2')]//span[contains(@class,'fw-bold')]"));
            int beforeQty = int.Parse(qtySpan.Text.Trim(), CultureInfo.InvariantCulture);

            IWebElement plusBtn = row.FindElement(By.XPath(".//div[contains(@class,'gap-2')]//button[normalize-space()='+']"));
            try
            {
                plusBtn.Click();
            }
            catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
            {
                ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", plusBtn);
            }

            var wait = CommonMethods.CreateWait(Driver, timeoutSeconds: 5);
            wait.Until(_ =>
            {
                try
                {
                    RenderedCartItem? updated = GetRenderedCartItems()
                        .FirstOrDefault(i => string.Equals(i.Title, productTitle, StringComparison.OrdinalIgnoreCase));
                    return updated != null && updated.Quantity == beforeQty + 1;
                }
                catch
                {
                    return false;
                }
            });
        }

        /// <summary>
        /// Steps the quantity of <paramref name="productTitle"/> up to <paramref name="targetQuantity"/>
        /// using the <c>+</c> button, stopping early if the <c>+</c> button disables at stock limit.
        /// </summary>
        public void SetProductQuantityViaStepper(string productTitle, int targetQuantity)
        {
            if (targetQuantity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(targetQuantity), "Stepper target quantity must be >= 1.");
            }

            RenderedCartItem current = GetRenderedCartItems()
                .FirstOrDefault(i => string.Equals(i.Title, productTitle, StringComparison.OrdinalIgnoreCase))
                ?? throw new NoSuchElementException($"Cart item '{productTitle}' not found on /cart.");

            while (current.Quantity < targetQuantity && IsIncrementButtonEnabled(productTitle))
            {
                IncrementProductQuantity(productTitle);
                current = GetRenderedCartItems()
                    .First(i => string.Equals(i.Title, productTitle, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Checks whether the <c>+</c> quantity button for <paramref name="productTitle"/> is currently enabled.
        /// </summary>
        public bool IsIncrementButtonEnabled(string productTitle)
        {
            IWebElement row = FindCartRowByProductTitle(productTitle);
            IWebElement plusBtn = row.FindElement(By.XPath(".//div[contains(@class,'gap-2')]//button[normalize-space()='+']"));
            return plusBtn.Enabled && plusBtn.GetAttribute("disabled") == null;
        }

        /// <summary>
        /// Checks whether the <c>-</c> quantity button for <paramref name="productTitle"/> is currently enabled.
        /// </summary>
        public bool IsDecrementButtonEnabled(string productTitle)
        {
            IWebElement row = FindCartRowByProductTitle(productTitle);
            IWebElement minusBtn = row.FindElement(By.XPath(".//div[contains(@class,'gap-2')]//button[1]"));
            return minusBtn.Enabled && minusBtn.GetAttribute("disabled") == null;
        }

        /// <summary>
        /// Attempts to force-enable and click the <c>-</c> button on a quantity-1 item to verify
        /// client/server protection against zero or negative cart quantities.
        /// </summary>
        public void ForceClickDecrementButton(string productTitle)
        {
            IWebElement row = FindCartRowByProductTitle(productTitle);
            IWebElement minusBtn = row.FindElement(By.XPath(".//div[contains(@class,'gap-2')]//button[1]"));

            ((IJavaScriptExecutor)Driver).ExecuteScript(@"
             arguments[0].removeAttribute('disabled');
             arguments[0].disabled = false;
             arguments[0].click();
         ", minusBtn);
        }

        /// <summary>
        /// Sends an authenticated <c>PUT /api/cart/items/{productId}</c> request with
        /// <c>{ "quantity": requestedQuantity }</c> using the active browser session's bearer token
        /// so SEL-06 can verify server-side rejection of zero, negative, and over-stock quantities.
        /// </summary>
        public CartQuantityApiResponse SendCartQuantityUpdateRequest(int productId, int requestedQuantity)
        {
            string url = $"{GlobalConstants.ApiBaseUrl}/cart/items/{productId}";
            object? rawResult = ((IJavaScriptExecutor)Driver).ExecuteAsyncScript(@"
                const endpoint = arguments[0];
                const qty = arguments[1];
                const done = arguments[arguments.length - 1];

                const findToken = (storage) => {
                    for (let i = 0; i < storage.length; i++) {
                        const val = storage.getItem(storage.key(i));
                        if (val && /^eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+$/.test(val.replace(/^""|""$/g, ''))) {
                            return val.replace(/^""|""$/g, '');
                        }
                    }
                    return null;
                };

                const token = findToken(localStorage) || findToken(sessionStorage);
                const headers = { 'Content-Type': 'application/json' };
                if (token) {
                    headers['Authorization'] = 'Bearer ' + token;
                }

                fetch(endpoint, {
                    method: 'PUT',
                    headers: headers,
                    credentials: 'include',
                    body: JSON.stringify({ quantity: qty })
                })
                .then(async res => {
                    const text = await res.text();
                    done({ status: res.status, body: text });
                })
                .catch(err => done({ status: 0, body: String(err) }));
            ", url, requestedQuantity);

            if (rawResult is IReadOnlyDictionary<string, object> dict)
            {
                int status = dict.TryGetValue("status", out object? s) ? Convert.ToInt32(s) : 0;
                string body = dict.TryGetValue("body", out object? b) ? b?.ToString() ?? string.Empty : string.Empty;
                return new CartQuantityApiResponse { StatusCode = status, ResponseBody = body };
            }

            return new CartQuantityApiResponse();
        }

        /// <summary>
        /// Empties the cart via the <c>Clear Cart</c> button if any items are currently present,
        /// handling browser <c>confirm()</c> alerts automatically if triggered.
        /// </summary>
        public void ClearCartIfNotEmpty()
        {
            if (GetRenderedCartItems().Count == 0)
            {
                return;
            }

            IWebElement? clearBtn = Driver.FindElements(ClearCartButton)
                .FirstOrDefault(b => b.Displayed && b.Enabled);

            if (clearBtn == null)
            {
                return;
            }

            try
            {
                clearBtn.Click();
            }
            catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
            {
                ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", clearBtn);
            }

            // Accept native browser confirmation dialog if Angular triggers window.confirm()
            try
            {
                Driver.SwitchTo().Alert().Accept();
            }
            catch (NoAlertPresentException)
            {
                // No native confirm dialog was used
            }

            var wait = CommonMethods.CreateWait(Driver, timeoutSeconds: 5);
            try
            {
                wait.Until(_ => GetRenderedCartItems().Count == 0);
            }
            catch (WebDriverTimeoutException)
            {
                // Let caller verify empty state if needed
            }
        }

        #endregion

        #region Scraping & Order Summary Queries

        /// <summary>
        /// Scrapes every rendered line item row in <c>/cart</c> with its title, listed unit price,
        /// discount percentage, quantity, and computed line total.
        /// </summary>
        public List<RenderedCartItem> GetRenderedCartItems()
        {
            var items = new List<RenderedCartItem>();
            try
            {
                foreach (IWebElement row in Driver.FindElements(CartItemRows))
                {
                    if (!row.Displayed)
                    {
                        continue;
                    }

                    string detailsText = row.FindElement(By.XPath(".//div[contains(@class,'flex-grow-1')]")).Text.Trim();
                    string[] lines = detailsText
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(l => l.Trim())
                        .Where(l => !string.IsNullOrWhiteSpace(l))
                        .ToArray();

                    string title = lines.Length > 0 ? lines[0] : string.Empty;
                    decimal unitPrice = lines.Length > 1 ? ParseCurrency(lines[1]) : 0m;

                    int discountPercent = 0;
                    if (lines.Length > 2)
                    {
                        Match discMatch = Regex.Match(lines[2], @"(\d+)\s*%");
                        if (discMatch.Success)
                        {
                            int.TryParse(discMatch.Groups[1].Value, out discountPercent);
                        }
                    }

                    string qtyText = row.FindElement(By.XPath(".//div[contains(@class,'gap-2')]//span[contains(@class,'fw-bold')]")).Text.Trim();
                    int.TryParse(qtyText, out int quantity);

                    string lineTotalText = row.FindElement(By.XPath(".//div[contains(@class,'text-end')]//div[contains(@class,'fw-bold')]")).Text.Trim();
                    decimal lineTotal = ParseCurrency(lineTotalText);

                    items.Add(new RenderedCartItem
                    {
                        Title = title,
                        ListedUnitPrice = unitPrice,
                        DiscountPercent = discountPercent,
                        Quantity = quantity,
                        LineTotalPrice = lineTotal
                    });
                }
            }
            catch (StaleElementReferenceException)
            {
                // Return partial list if DOM re-rendered mid-read
            }

            return items;
        }

        /// <summary>
        /// Reads the total item quantity reported inside Order Summary (<c>Items (N)</c>).
        /// </summary>
        public int GetOrderSummaryItemsCount()
        {
            string text = GetText(SummaryItemsRow, timeoutSeconds: 5);
            Match match = Regex.Match(text, @"Items\s*\((\d+)\)", RegexOptions.IgnoreCase);
            return match.Success && int.TryParse(match.Groups[1].Value, out int count) ? count : 0;
        }

        /// <summary>
        /// Reads the <c>Items (N)</c> subtotal dollar figure from Order Summary.
        /// </summary>
        public decimal GetOrderSummarySubtotal()
        {
            IWebElement row = CommonMethods.WaitForVisible(Driver, SummaryItemsRow, timeoutSeconds: 5);
            string amountText = row.FindElement(By.XPath(".//span[last()]")).Text.Trim();
            return ParseCurrency(amountText);
        }

        /// <summary>
        /// Reads the grand <c>Total</c> dollar figure from Order Summary.
        /// </summary>
        public decimal GetOrderSummaryTotal()
        {
            string amountText = GetText(SummaryTotalAmount, timeoutSeconds: 5);
            return ParseCurrency(amountText);
        }

        public static decimal ParseCurrency(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return 0m;
            }

            Match match = Regex.Match(rawText, @"-?\d+(?:,\d{3})*(?:\.\d+)?");
            return match.Success && decimal.TryParse(
                match.Value,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out decimal parsed)
                ? parsed
                : 0m;
        }

        private IWebElement FindCartRowByProductTitle(string productTitle)
        {
            foreach (IWebElement row in Driver.FindElements(CartItemRows))
            {
                string title = row.FindElement(By.XPath(".//div[contains(@class,'flex-grow-1')]")).Text
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault()?.Trim() ?? string.Empty;

                if (string.Equals(title, productTitle, StringComparison.OrdinalIgnoreCase))
                {
                    return row;
                }
            }

            throw new NoSuchElementException($"Cart row for product '{productTitle}' was not found on /cart.");
        }

        #endregion
    }
}