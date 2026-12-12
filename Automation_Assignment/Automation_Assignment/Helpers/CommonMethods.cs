using System;
using System.IO;
using System.Linq;
using Automation_Assignment.Data;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Provides reusable Selenium WebDriver wait wrappers, fault-tolerant element interactions,
    /// and screenshot capture utilities shared across all Page Object Models and test suites.
    /// </summary>
    public static class CommonMethods
    {
        #region Explicit Waits

        /// <summary>
        /// Creates a <see cref="WebDriverWait"/> configured with the specified timeout.
        /// </summary>
        public static WebDriverWait CreateWait(
            IWebDriver driver,
            int timeoutSeconds = GlobalConstants.DefaultTimeoutSeconds)
        {
            return new WebDriverWait(driver, TimeSpan.FromSeconds(timeoutSeconds));
        }

        /// <summary>
        /// Waits until an element matching <paramref name="locator"/> is present and visible in the DOM.
        /// </summary>
        public static IWebElement WaitForVisible(
            IWebDriver driver,
            By locator,
            int timeoutSeconds = GlobalConstants.DefaultTimeoutSeconds)
        {
            return CreateWait(driver, timeoutSeconds).Until(drv =>
            {
                try
                {
                    IWebElement? el = drv.FindElements(locator).FirstOrDefault();
                    return el != null && el.Displayed ? el : null;
                }
                catch (StaleElementReferenceException)
                {
                    return null;
                }
            })!;
        }

        /// <summary>
        /// Waits until an element matching <paramref name="locator"/> is visible and enabled for clicking.
        /// </summary>
        public static IWebElement WaitForClickable(
            IWebDriver driver,
            By locator,
            int timeoutSeconds = GlobalConstants.DefaultTimeoutSeconds)
        {
            return CreateWait(driver, timeoutSeconds).Until(drv =>
            {
                try
                {
                    IWebElement? el = drv.FindElements(locator).FirstOrDefault();
                    return el != null && el.Displayed && el.Enabled ? el : null;
                }
                catch (StaleElementReferenceException)
                {
                    return null;
                }
            })!;
        }

        #endregion

        #region Reusable UI Interactions & Safe Queries

        /// <summary>
        /// Waits for an input field to become visible, clears any existing text, and types
        /// <paramref name="text"/> when non-empty.
        /// </summary>
        public static void EnterText(
            IWebDriver driver,
            By locator,
            string? text,
            int timeoutSeconds = GlobalConstants.DefaultTimeoutSeconds)
        {
            IWebElement element = WaitForVisible(driver, locator, timeoutSeconds);
            element.Clear();

            if (!string.IsNullOrEmpty(text))
            {
                element.SendKeys(text);
            }
        }

        /// <summary>
        /// Waits for an element to become clickable and clicks it, falling back to a JavaScript
        /// click if another element intercepts the standard WebDriver click.
        /// </summary>
        public static void ClickElement(
            IWebDriver driver,
            By locator,
            int timeoutSeconds = GlobalConstants.DefaultTimeoutSeconds)
        {
            IWebElement element = WaitForClickable(driver, locator, timeoutSeconds);
            try
            {
                element.Click();
            }
            catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
            {
                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", element);
            }
        }

        /// <summary>
        /// Attempts to click a visible button only if it is currently enabled; returns false if disabled or missing.
        /// </summary>
        public static bool TryClickIfEnabled(IWebDriver driver, By locator, int timeoutSeconds = 3)
        {
            try
            {
                IWebElement element = WaitForVisible(driver, locator, timeoutSeconds);
                if (!element.Enabled)
                {
                    return false;
                }

                try
                {
                    element.Click();
                }
                catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
                {
                    ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", element);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Safely checks whether at least one matching element is currently displayed without throwing.
        /// </summary>
        public static bool IsElementDisplayed(IWebDriver driver, By locator)
        {
            try
            {
                return driver.FindElements(locator).Any(el => el.Displayed);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Waits briefly for an element to become visible and returns its trimmed text,
        /// or <see cref="string.Empty"/> on timeout or stale reference.
        /// </summary>
        public static string SafeGetText(IWebDriver driver, By locator, int timeoutSeconds = 5)
        {
            try
            {
                return WaitForVisible(driver, locator, timeoutSeconds).Text.Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        #endregion

        #region Screenshots

        /// <summary>
        /// Captures a full-viewport PNG screenshot into <see cref="GlobalConstants.ScreenshotsFolderPath"/>
        /// and returns the saved file path (or empty string if capture fails).
        /// </summary>
        public static string TakeScreenShot(string label = "screenshot")
        {
            try
            {
                if (ManageDriver.driver is not ITakesScreenshot screenshotDriver)
                {
                    throw new InvalidOperationException("WebDriver is not initialized or does not support screenshots.");
                }

                Directory.CreateDirectory(GlobalConstants.ScreenshotsFolderPath);

                string sanitized = new string((label ?? "screenshot")
                    .Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_')
                    .ToArray()).Trim('_');
                string safeLabel = string.IsNullOrWhiteSpace(sanitized) ? "screenshot" : sanitized;

                Screenshot screenshot = screenshotDriver.GetScreenshot();
                string screenshotFilePath = Path.Combine(
                    GlobalConstants.ScreenshotsFolderPath,
                    $"{DateTime.Now:yyyyMMdd_HHmmss}_{safeLabel}_{Guid.NewGuid():N}.png");

                screenshot.SaveAsFile(screenshotFilePath);
                return screenshotFilePath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TakeScreenShot Error] {ex.Message}");
                return string.Empty;
            }
        }

        #endregion
    }
}