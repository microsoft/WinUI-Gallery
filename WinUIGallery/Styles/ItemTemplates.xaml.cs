// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinUIGallery;

public sealed partial class ItemTemplates : ResourceDictionary
{
    public ItemTemplates()
    {
        InitializeComponent();
    }

    private void SubtitleText_IsTextTrimmedChanged(TextBlock sender, IsTextTrimmedChangedEventArgs args)
    {
        ToolTipService.SetToolTip(sender, sender.IsTextTrimmed ? sender.Text : null);
    }
}
