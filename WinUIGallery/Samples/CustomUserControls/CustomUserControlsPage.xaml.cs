// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace WinUIGallery.ControlPages;

public sealed partial class CustomUserControlsPage : Page
{
    private static bool _customControlResourcesLoaded;

    private static void EnsureCustomControlResources()
    {
        if (_customControlResourcesLoaded)
        {
            return;
        }

        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Samples/CustomUserControls/CounterControl.xaml")
        });
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Samples/CustomUserControls/ValidatedPasswordBox.xaml")
        });
        _customControlResourcesLoaded = true;
    }

    public CustomUserControlsPage()
    {
        EnsureCustomControlResources();
        InitializeComponent();
    }
}
