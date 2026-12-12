using System;
using System.IO;
using AventStack.ExtentReports;
using Automation_Assignment.Data;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Facade matching <c>InitReport()</c>, <c>FailTest(test, ex)</c>, and <c>FlushReport()</c>
    /// while delegating report lifecycle and screenshot capture to <see cref="ExtentReportManager"/>
    /// and <see cref="CommonMethods.TakeScreenShot"/>.
    /// </summary>
    public static class ReportManager
    {
        /// <summary>
        /// Creates report and screenshot directories and initializes the HTML reporter.
        /// </summary>
        public static void InitReport() => ExtentReportManager.InitializeReport();

        /// <summary>
        /// Creates a named test node in the report (such as SEL-01 through SEL-06).
        /// </summary>
        public static ExtentTest CreateTest(string testName, string? description = null) =>
            ExtentReportManager.CreateTest(testName, description);

        /// <summary>
        /// Logs an informational step on <paramref name="test"/> (or the current active test if null).
        /// </summary>
        public static void LogInfo(string details, ExtentTest? test = null)
        {
            ExtentTest? target = test ?? ExtentReportManager.CurrentTest;
            target?.Info(details);
        }

        /// <summary>
        /// Logs a passing step on <paramref name="test"/> (or the current active test if null).
        /// </summary>
        public static void LogPass(string details, ExtentTest? test = null)
        {
            ExtentTest? target = test ?? ExtentReportManager.CurrentTest;
            target?.Pass(details);
        }

        /// <summary>
        /// Captures a screenshot via <see cref="CommonMethods.TakeScreenShot"/>, marks the failure,
        /// and attaches the screenshot to the report entry.
        /// </summary>
        public static string FailTest(ExtentTest? test, Exception ex, string label = "Failure")
        {
            string details = $"{ex.GetType().Name}: {ex.Message}";
            string screenshotPath = CommonMethods.TakeScreenShot(label);

            ExtentTest? target = test ?? ExtentReportManager.CurrentTest;
            if (target != null)
            {
                if (!string.IsNullOrWhiteSpace(screenshotPath) && File.Exists(screenshotPath))
                {
                    var media = MediaEntityBuilder
                        .CreateScreenCaptureFromPath(screenshotPath)
                        .Build();
                    target.Fail($"{details} (Screenshot: {Path.GetFileName(screenshotPath)})", media);
                }
                else
                {
                    target.Fail(details);
                }
            }

            return screenshotPath;
        }

        /// <summary>
        /// Writes all test results and attachments to <see cref="GlobalConstants.ReportFilePath"/>.
        /// </summary>
        public static void FlushReport() => ExtentReportManager.FlushReport();
    }
}