using System;
using System.Linq;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    /// <summary>
    /// Base Page Object Model providing shared WebDriver initialization, navigation waits,
    /// and thin wrappers over <see cref="CommonMethods"/> so derived pages stay concise and DRY.
    /// </summary>
    public abstract class BasePage
    {
        protected readonly IWebDriver Driver;

        protected BasePage(IWebDriver? driver = null)
        {
            Driver = driver ?? ManageDriver.driver
                ?? throw new InvalidOperationException("WebDriver is not initialized.");
        }

        /// <summary>
        /// Navigates to <paramref name="url"/> and waits until <paramref name="readyLocator"/> is visible.
        /// </summary>
        protected void NavigateAndWait(string url, By readyLocator)
        {
            Driver.Navigate().GoToUrl(url);
            CommonMethods.WaitForVisible(Driver, readyLocator);
        }

        protected void EnterText(By locator, string? value) =>
            CommonMethods.EnterText(Driver, locator, value);

        protected void Click(By locator) =>
            CommonMethods.ClickElement(Driver, locator);

        protected bool TryClickIfEnabled(By locator, int timeoutSeconds = 3) =>
            CommonMethods.TryClickIfEnabled(Driver, locator, timeoutSeconds);

        protected bool IsDisplayed(By locator) =>
            CommonMethods.IsElementDisplayed(Driver, locator);

        protected string GetText(By locator, int timeoutSeconds = 5) =>
            CommonMethods.SafeGetText(Driver, locator, timeoutSeconds);

        /// <summary>
        /// Verifies that all specified form controls are present, displayed, and enabled (for inputs).
        /// </summary>
        protected bool AreControlsResponsive(params By[] locators)
        {
            try
            {
                return locators.All(loc =>
                {
                    IWebElement el = Driver.FindElement(loc);
                    bool isButton = string.Equals(el.TagName, "button", StringComparison.OrdinalIgnoreCase);
                    return el.Displayed && (isButton || el.Enabled);
                });
            }
            catch
            {
                return false;
            }
        }
    }
}