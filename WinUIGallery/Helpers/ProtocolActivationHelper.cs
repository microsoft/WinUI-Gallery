// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Linq;
using WinUIGallery.Models;
using WinUIGallery.Pages;

namespace WinUIGallery.Helpers;

internal static class ProtocolActivationHelper
{
    private const string ItemRoute = "item";
    private const string CategoryRoute = "category";

    private static readonly Dictionary<string, string> LegacyIdAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Colors"] = "Color",
        ["CreateMultipleWindows"] = "Windowing",
        ["Design_Guidance"] = "DesignItem",
        ["FilePicker"] = "StoragePickers",
        ["RadioButtons"] = "RadioButton",
        ["XamlFundamentalsItem"] = "FundamentalsItem",
    };

    public static (Type PageType, string Arguments) Resolve(Uri? uri, IEnumerable<ControlInfoDataGroup> groups)
    {
        if (uri is null)
        {
            return (typeof(HomePage), string.Empty);
        }

        (string? routeKind, string? rawTargetId) = ExtractTarget(uri);
        if (string.IsNullOrEmpty(rawTargetId))
        {
            return (typeof(HomePage), string.Empty);
        }

        string targetId = LegacyIdAliases.TryGetValue(rawTargetId, out string? mappedId)
            ? mappedId
            : rawTargetId;

        if (targetId.Equals("AllControls", StringComparison.OrdinalIgnoreCase))
        {
            return (typeof(AllControlsPage), "AllControls");
        }

        if (targetId.Equals("NewControls", StringComparison.OrdinalIgnoreCase))
        {
            return (typeof(HomePage), string.Empty);
        }

        IReadOnlyList<ControlInfoDataGroup> groupList = groups as IReadOnlyList<ControlInfoDataGroup> ?? groups.ToList();

        if (string.Equals(routeKind, ItemRoute, StringComparison.OrdinalIgnoreCase))
        {
            if (TryFindItem(groupList, targetId, out string? itemId))
            {
                return (typeof(ItemPage), itemId);
            }

            if (TryFindGroup(groupList, targetId, out string? groupId))
            {
                return (typeof(SectionPage), groupId);
            }
        }
        else
        {
            if (TryFindGroup(groupList, targetId, out string? groupId))
            {
                return (typeof(SectionPage), groupId);
            }

            if (TryFindItem(groupList, targetId, out string? itemId))
            {
                return (typeof(ItemPage), itemId);
            }
        }

        return (typeof(HomePage), string.Empty);
    }

    private static (string? RouteKind, string? TargetId) ExtractTarget(Uri uri)
    {
        string[] segments = uri.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (!string.IsNullOrEmpty(uri.Host))
        {
            if (IsRoutePrefix(uri.Host))
            {
                return segments.Length == 1
                    ? (uri.Host, segments[0])
                    : (uri.Host, null);
            }

            if (segments.Length == 0)
            {
                return (null, uri.Host);
            }

            if (segments.Length == 1)
            {
                return (null, segments[0]);
            }

            return (null, null);
        }

        if (segments.Length == 2 && IsRoutePrefix(segments[0]))
        {
            return (segments[0], segments[1]);
        }

        if (segments.Length == 1 && !IsRoutePrefix(segments[0]))
        {
            return (null, segments[0]);
        }

        return (null, null);
    }

    private static bool IsRoutePrefix(string value)
    {
        return value.Equals(ItemRoute, StringComparison.OrdinalIgnoreCase) ||
            value.Equals(CategoryRoute, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryFindGroup(IEnumerable<ControlInfoDataGroup> groups, string targetId, out string groupId)
    {
        ControlInfoDataGroup? match = groups.FirstOrDefault(
            g => g.UniqueId.Equals(targetId, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            groupId = match.UniqueId;
            return true;
        }

        groupId = string.Empty;
        return false;
    }

    private static bool TryFindItem(IEnumerable<ControlInfoDataGroup> groups, string targetId, out string itemId)
    {
        ControlInfoDataItem? match = groups
            .SelectMany(g => g.Items)
            .FirstOrDefault(i => i.UniqueId.Equals(targetId, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            itemId = match.UniqueId;
            return true;
        }

        itemId = string.Empty;
        return false;
    }
}