using System;
using System.IO;
using System.Linq;
using System.Net;
using AventStack.ExtentReports;
using AventStack.ExtentReports.Reporter;
using AventStack.ExtentReports.Reporter.Config;
using Automation_Assignment.Data;
using OpenQA.Selenium;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Thread-safe manager for ExtentReports v5 (<see cref="ExtentSparkReporter"/>),
    /// providing numbered run entries, scenario category tags, clean HTML step logs,
    /// child nodes for sub-cases/defects, and per-failure screenshot attachments.
    /// </summary>
    public static class ExtentReportManager
    {
        private static readonly object SyncRoot = new();
        private static ExtentReports? _extent;
        private static readonly AsyncLocal<ExtentTest?> _currentTest = new();
        private static int _runSequence = 0;

        public static ExtentTest? CurrentTest => _currentTest.Value;

        public static void InitializeReport()
        {
            lock (SyncRoot)
            {
                if (_extent != null)
                {
                    return;
                }

                Directory.CreateDirectory(GlobalConstants.ReportFolderPath);
                Directory.CreateDirectory(GlobalConstants.ScreenshotsFolderPath);

                var sparkReporter = new ExtentSparkReporter(GlobalConstants.ReportFilePath);
                sparkReporter.Config.Theme = Theme.Standard;
                sparkReporter.Config.DocumentTitle = "EduShop QA Report";
                sparkReporter.Config.ReportName = "EduShop (.NET 9 + Selenium) Test Execution Report";

                _extent = new ExtentReports();
                _extent.AttachReporter(sparkReporter);
                _extent.AddSystemInfo("Target App", GlobalConstants.BaseUrl);
                _extent.AddSystemInfo("API Endpoint", GlobalConstants.ApiBaseUrl);
                _extent.AddSystemInfo("Database", "PostgreSQL (ecommerce_db : 5433)");
                _extent.AddSystemInfo("Screenshots Dir", GlobalConstants.ScreenshotsFolderPath);
            }
        }

        /// <summary>
        /// Creates a numbered, categorized top-level test entry and marks it active.
        /// </summary>
        public static ExtentTest CreateTest(string testName, string? description = null, params string[] categories)
        {
            InitializeReport();

            int seq;
            ExtentTest test;
            lock (SyncRoot)
            {
                seq = ++_runSequence;
                string formattedName = $"#{seq:D2} | {testName}";
                test = string.IsNullOrWhiteSpace(description)
                    ? _extent!.CreateTest(formattedName)
                    : _extent!.CreateTest(formattedName, description);

                if (categories != null && categories.Length > 0)
                {
                    foreach (string cat in categories.Where(c => !string.IsNullOrWhiteSpace(c)))
                    {
                        test.AssignCategory(cat.Trim());
                    }
                }
            }

            test.Info($"<b>Run Order:</b> #{seq:D2} | <b>Started:</b> {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _currentTest.Value = test;
            return test;
        }

        /// <summary>
        /// Creates a child node under the current test so individual sub-cases or defects
        /// stay organized with their own details and screenshot.
        /// </summary>
        public static ExtentTest CreateChildTest(string nodeName, string? description = null, string? category = null)
        {
            InitializeReport();
            ExtentTest node = _currentTest.Value == null
                ? CreateTest(nodeName, description, category is null ? Array.Empty<string>() : new[] { category })
                : (string.IsNullOrWhiteSpace(description)
                    ? _currentTest.Value.CreateNode(nodeName)
                    : _currentTest.Value.CreateNode(nodeName, description));

            if (!string.IsNullOrWhiteSpace(category))
            {
                node.AssignCategory(category.Trim());
            }

            return node;
        }

        public static void LogInfo(string details, ExtentTest? targetTest = null)
        {
            (targetTest ?? _currentTest.Value)?.Info(FormatHtml(details));
        }

        public static void LogPass(string details, ExtentTest? targetTest = null)
        {
            (targetTest ?? _currentTest.Value)?.Pass($"<b>PASS:</b> {FormatHtml(details)}");
        }

        public static void LogWarning(string details, ExtentTest? targetTest = null)
        {
            (targetTest ?? _currentTest.Value)?.Warning($"<b>WARN:</b> {FormatHtml(details)}");
        }

        public static string? LogFailureWithScreenshot(
            IWebDriver? driver,
            string label,
            string details,
            ExtentTest? targetTest = null)
        {
            string? savedPath = CaptureScreenshot(driver, label);
            ExtentTest? test = targetTest ?? _currentTest.Value;
            string safeDetails = FormatHtml(details);

            if (test != null)
            {
                if (!string.IsNullOrWhiteSpace(savedPath) && File.Exists(savedPath))
                {
                    var media = MediaEntityBuilder
                        .CreateScreenCaptureFromPath(savedPath)
                        .Build();
                    test.Fail(
                        $"<b>FAIL:</b> {safeDetails}<br/><b>Screenshot:</b> {WebUtility.HtmlEncode(Path.GetFileName(savedPath))}",
                        media);
                }
                else
                {
                    test.Fail($"<b>FAIL:</b> {safeDetails}");
                }
            }

            return savedPath;
        }

        public static string? CaptureScreenshot(IWebDriver? driver, string label)
        {
            if (driver is not ITakesScreenshot screenshotDriver)
            {
                return null;
            }

            try
            {
                Directory.CreateDirectory(GlobalConstants.ScreenshotsFolderPath);
                string safeLabel = new string(label
                    .Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')
                    .ToArray()).Trim('_');
                if (string.IsNullOrWhiteSpace(safeLabel))
                {
                    safeLabel = "Failure";
                }

                string fileName = $"{safeLabel}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
                string fullPath = Path.Combine(GlobalConstants.ScreenshotsFolderPath, fileName);

                Screenshot shot = screenshotDriver.GetScreenshot();
                shot.SaveAsFile(fullPath);
                return fullPath;
            }
            catch
            {
                return null;
            }
        }

        public static void FlushReport()
        {
            lock (SyncRoot)
            {
                _extent?.Flush();
            }
        }

        private static string FormatHtml(string text) =>
            WebUtility.HtmlEncode(text ?? string.Empty).Replace("&#xA;", "<br/>").Replace("\n", "<br/>");
    }
}