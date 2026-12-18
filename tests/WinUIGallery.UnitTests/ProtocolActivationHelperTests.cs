// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using WinUIGallery.Helpers;
using WinUIGallery.Models;
using WinUIGallery.Pages;

namespace WinUIGallery.UnitTests;

[TestClass]
public class ProtocolActivationHelperTests
{
    private static readonly IReadOnlyList<ControlInfoDataGroup> SampleGroups =
    [
        CreateGroup("FundamentalsItem", "Binding"),
        CreateGroup("DesignItem", "Color"),
        CreateGroup("DateAndTime", "CalendarView"),
        CreateGroup("BasicInput", "DropDownButton", "RadioButton"),
        CreateGroup("Layout", "Border"),
        CreateGroup("MultipleWindows", "Windowing"),
        CreateGroup("System", "StoragePickers"),
    ];

    [TestMethod]
    [DataRow("winui3gallery://item/DropDownButton", typeof(ItemPage), "DropDownButton")]
    [DataRow("winui3gallerydev://item/DropDownButton", typeof(ItemPage), "DropDownButton")]
    [DataRow("winui3gallery://item/DropdownButton", typeof(ItemPage), "DropDownButton")]
    [DataRow("winui3gallery://ITEM/dropdownbutton/", typeof(ItemPage), "DropDownButton")]
    [DataRow("winui3gallery://item/DropDownButton?source=docs#sample", typeof(ItemPage), "DropDownButton")]
    [DataRow("winui3gallery://category/DateAndTime", typeof(SectionPage), "DateAndTime")]
    [DataRow("winui3gallery://category/dateandtime", typeof(SectionPage), "DateAndTime")]
    [DataRow("winui3gallery:/category/DateAndTime", typeof(SectionPage), "DateAndTime")]
    [DataRow("winui3gallery:/category/Layout", typeof(SectionPage), "Layout")]
    [DataRow("winui3gallery:/category/MultipleWindows", typeof(SectionPage), "MultipleWindows")]
    [DataRow("winui3gallery:///category/Layout", typeof(SectionPage), "Layout")]
    [DataRow("winui3gallery:/item/DropdownButton", typeof(ItemPage), "DropDownButton")]
    [DataRow("winui3gallery://item/Colors", typeof(ItemPage), "Color")]
    [DataRow("winui3gallery://item/colors", typeof(ItemPage), "Color")]
    [DataRow("winui3gallery:/item/Colors", typeof(ItemPage), "Color")]
    [DataRow("winui3gallery://item/CreateMultipleWindows", typeof(ItemPage), "Windowing")]
    [DataRow("winui3gallery://item/FilePicker", typeof(ItemPage), "StoragePickers")]
    [DataRow("winui3gallery://item/RadioButtons", typeof(ItemPage), "RadioButton")]
    [DataRow("winui3gallery://category/Design_Guidance", typeof(SectionPage), "DesignItem")]
    [DataRow("winui3gallery:/category/XamlFundamentalsItem", typeof(SectionPage), "FundamentalsItem")]
    [DataRow("winui3gallery://item/AllControls", typeof(AllControlsPage), "AllControls")]
    [DataRow("winui3gallery://AllControls", typeof(AllControlsPage), "AllControls")]
    [DataRow("winui3gallery://item/allcontrols", typeof(AllControlsPage), "AllControls")]
    [DataRow("winui3gallery://item/NewControls", typeof(HomePage), "")]
    [DataRow("winui3gallery://item/UnknownSample", typeof(HomePage), "")]
    [DataRow("winui3gallery://item/", typeof(HomePage), "")]
    [DataRow("winui3gallery://item/DropDownButton/extra", typeof(HomePage), "")]
    public void ResolveMapsProtocolUrisToExpectedPages(string uriText, Type expectedPageType, string expectedArguments)
    {
        (Type pageType, string arguments) = ProtocolActivationHelper.Resolve(new Uri(uriText), SampleGroups);

        Assert.AreEqual(expectedPageType, pageType);
        Assert.AreEqual(expectedArguments, arguments);
    }

    [TestMethod]
    public void ResolveReturnsHomePageForNullUri()
    {
        (Type pageType, string arguments) = ProtocolActivationHelper.Resolve(null, SampleGroups);

        Assert.AreEqual(typeof(HomePage), pageType);
        Assert.AreEqual(string.Empty, arguments);
    }

    private static ControlInfoDataGroup CreateGroup(string groupId, params string[] itemIds)
    {
        ControlInfoDataGroup group = new()
        {
            UniqueId = groupId,
            Title = groupId,
        };

        foreach (string itemId in itemIds)
        {
            group.Items.Add(new ControlInfoDataItem
            {
                UniqueId = itemId,
                Title = itemId,
            });
        }

        return group;
    }
}