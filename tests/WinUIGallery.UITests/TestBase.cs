// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.VisualStudio.TestTools.UnitTesting.Logging;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium.Windows;
using OpenQA.Selenium.Interactions;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace WinUIGallery.UITests;

public class TestBase
{
    private const int MaxNavigationAttempts = 3;

    public static WindowsDriver<WindowsElement> Session => SessionManager.Session;

    public static void OpenControlPage(string name)
    {
        var search = Session.FindElementByName("Search controls and samples...");
        search.Clear();

        search.SendKeys(name);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                // A click can navigate successfully before WinAppDriver reports a stale element.
                if (attempt == 1 || WaitForPageHeader(name) is null)
                {
                    GetElementByName(name).Click();
                }

                Assert.IsNotNull(WaitForPageHeader(name), "Failed to find matching page header for page: " + name);
                return;
            }
            catch (WebDriverException exception) when (attempt < MaxNavigationAttempts &&
                (exception is StaleElementReferenceException ||
                 exception.Message.Contains("no longer attached to the DOM", StringComparison.Ordinal)))
            {
                Logger.LogMessage(
                    "Stale element navigating to '{0}' (attempt {1} of {2}). Rechecking the page before retrying.",
                    name,
                    attempt,
                    MaxNavigationAttempts);
            }
        }
    }

    public static WindowsElement GetElementByName(string name)
    {
        for (int i = 0; i < 100; i++)
        {
            Thread.Sleep(50);
            var element = Session.FindElementByName(name);
            if (element != null)
            {
                return element;
            }
        }
        return null;
    }

    private static WindowsElement WaitForPageHeader(string name)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(5))
        {
            var header = Session.FindElementsByAccessibilityId("PageHeader").FirstOrDefault();
            if (header != null && header.Text == name)
            {
                return header;
            }
            Thread.Sleep(50);
        }
        return null;
    }

    public static void TypeText(string text)
    {
        var actions = new Actions(Session);
        actions.SendKeys(text).Perform();
    }
}