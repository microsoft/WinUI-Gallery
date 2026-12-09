//*********************************************************
//
// Copyright (c) Microsoft. All rights reserved.
// THIS CODE IS PROVIDED *AS IS* WITHOUT WARRANTY OF
// ANY KIND, EITHER EXPRESS OR IMPLIED, INCLUDING ANY
// IMPLIED WARRANTIES OF FITNESS FOR A PARTICULAR
// PURPOSE, MERCHANTABILITY, OR NON-INFRINGEMENT.
//
//*********************************************************
using Microsoft.UI.Xaml.Controls;
using Windows.UI;
using Microsoft.UI.Xaml.Media;

namespace AppUIBasics.ControlPages
{
    public sealed partial class RadioButtonsPage : Page
    {
        public RadioButtonsPage()
        {
            this.InitializeComponent();
        }

        private void BackgroundColor_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ControlOutput != null && sender is RadioButtons rb)
            {
                string colorName = rb.SelectedItem as string;
                switch (colorName)
                {
                    case "Yellow":
                        ControlOutput.Background = new SolidColorBrush(Microsoft.UI.Colors.Yellow);
                        break;
                    case "Green":
                        ControlOutput.Background = new SolidColorBrush(Microsoft.UI.Colors.Green);
                        break;
                    case "White":
                        ControlOutput.Background = new SolidColorBrush(Microsoft.UI.Colors.White);
                        break;
                }
            }
        }

        private void BorderBrush_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ControlOutput != null && sender is RadioButtons rb)
            {
                string colorName = rb.SelectedItem as string;
                switch (colorName)
                {
                    case "Yellow":
                        ControlOutput.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gold);
                        break;
                    case "Green":
                        ControlOutput.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.DarkGreen);
                        break;
                    case "White":
                        ControlOutput.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.White);
                        break;
                }
            }
        }
    }
}
