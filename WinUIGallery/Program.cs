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
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace AppUIBasics
{
    /// <summary>
    /// The UWP app ran as a single instance. A desktop app starts a new process for every launch,
    /// so this entry point hands a second launch or winui2gallery: link to the running instance.
    /// </summary>
    public static class Program
    {
        private static volatile DispatcherQueue uiQueue;

        [STAThread]
        private static int Main(string[] args)
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();

            if (RedirectToRunningInstance())
            {
                return 0;
            }

            Application.Start(p =>
            {
                uiQueue = DispatcherQueue.GetForCurrentThread();
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(uiQueue));
                _ = new App();
            });

            return 0;
        }

        private static bool RedirectToRunningInstance()
        {
            AppActivationArguments activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
            AppInstance mainInstance = AppInstance.FindOrRegisterForKey("main");
            if (mainInstance.IsCurrent)
            {
                mainInstance.Activated += OnActivated;
                return false;
            }

            // Redirect on another thread and wait with a COM-aware wait, so this STA thread is not blocked.
            bool redirected = false;
            IntPtr done = CreateEvent(IntPtr.Zero, true, false, null);
            Task.Run(() =>
            {
                try
                {
                    mainInstance.RedirectActivationToAsync(activationArgs).AsTask().Wait();
                    redirected = true;
                }
                catch (Exception)
                {
                    // The running instance went away before it took the activation.
                }
                finally
                {
                    SetEvent(done);
                }
            });
            _ = CoWaitForMultipleObjects(0, uint.MaxValue, 1, new[] { done }, out _);
            CloseHandle(done);

            if (!redirected)
            {
                // Start normally instead, as the running instance if the key is free again.
                AppInstance retry = AppInstance.FindOrRegisterForKey("main");
                if (retry.IsCurrent)
                {
                    retry.Activated += OnActivated;
                }

                return false;
            }

            // The user started this process, so it may move the running instance's window to the front.
            try
            {
                SetForegroundWindow(Process.GetProcessById((int)mainInstance.ProcessId).MainWindowHandle);
            }
            catch (ArgumentException)
            {
                // The running instance has exited.
            }

            return true;
        }

        private static void OnActivated(object sender, AppActivationArguments args)
        {
            // Raised on a background thread while the redirecting process waits. Copy the arguments now:
            // they belong to that process, which exits as soon as this handler returns.
            if (args.Data is not Windows.ApplicationModel.Activation.IActivatedEventArgs data)
            {
                return;
            }

            App.ActivationInfo activation = App.ActivationInfo.From(data);

            // A launch can arrive before start-up has created the UI thread's queue.
            for (int i = 0; i < 100 && uiQueue == null; i++)
            {
                Thread.Sleep(50);
            }

            uiQueue?.TryEnqueue(() => ((App)Application.Current).OnRedirectedActivation(activation));
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetEvent(IntPtr hEvent);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("ole32.dll")]
        private static extern int CoWaitForMultipleObjects(uint dwFlags, uint dwTimeout, uint cHandles, IntPtr[] pHandles, out uint lpdwindex);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
    }
}
