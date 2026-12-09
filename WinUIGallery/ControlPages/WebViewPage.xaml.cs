//*********************************************************
//
// Copyright (c) Microsoft. All rights reserved.
// THIS CODE IS PROVIDED *AS IS* WITHOUT WARRANTY OF
// ANY KIND, EITHER EXPRESS OR IMPLIED, INCLUDING ANY
// IMPLIED WARRANTIES OF FITNESS FOR A PARTICULAR
// PURPOSE, MERCHANTABILITY, OR NON-INFRINGEMENT.
//
//*********************************************************
using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AppUIBasics.ControlPages
{
    public sealed partial class WebViewPage : Page
    {
        public WebViewPage()
        {
            this.InitializeComponent();
        }

        private async void WebViewPage_Loaded(object sender, RoutedEventArgs e)
        {
            await WebViewControl.EnsureCoreWebView2Async();
            if (WebViewControl.Source == null)
            {
                WebViewControl.Source = new Uri("https://docs.microsoft.com/en-us/windows/uwp/design/controls-and-patterns/web-view");
            }
        }
    }
}
