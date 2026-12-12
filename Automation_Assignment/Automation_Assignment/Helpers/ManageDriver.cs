using System;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Manages the shared Chrome WebDriver lifecycle across the MSTest assembly execution,
    /// handling initialization, window sizing, and fault-tolerant teardown.
    /// </summary>
    public static class ManageDriver
    {
        /// <summary>
        /// Shared active browser instance initialized during assembly startup.
        /// </summary>
        public static IWebDriver? driver;

        /// <summary>
        /// Starts a new ChromeDriver instance if one is not already active.
        /// </summary>
        public static void InitializeDriver()
        {
            if (driver is not null)
            {
                return;
            }

            var options = new ChromeOptions();
            options.AddArgument("--start-maximized");
            driver = new ChromeDriver(options);
        }

        /// <summary>
        /// Ensures a driver session exists and maximizes the browser window.
        /// </summary>
        public static void MaximizeWindow()
        {
            if (driver is null)
            {
                InitializeDriver();
            }

            driver?.Manage().Window.Maximize();
        }

        /// <summary>
        /// Safely closes and disposes the active WebDriver session, guaranteeing reference cleanup
        /// even if the browser window was already terminated externally.
        /// </summary>
        public static void CloseDriver()
        {
            if (driver is null)
            {
                return;
            }

            try
            {
                driver.Quit();
            }
            catch
            {
                // Ignore teardown errors if the browser process already exited
            }
            finally
            {
                driver.Dispose();
                driver = null;
            }
        }
    }
}