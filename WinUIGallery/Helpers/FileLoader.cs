// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Storage;

namespace WinUIGallery.Helpers;

internal partial class FileLoader
{
    public static string GetFullPath(string relativeFilePath)
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, relativeFilePath));
    }

    public static async Task<Stream> OpenReadStreamAsync(string relativeFilePath)
    {
        string sourcePath = GetFullPath(relativeFilePath);
        if (File.Exists(sourcePath))
        {
            return new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }

        Uri sourceUri = new Uri("ms-appx:///" + relativeFilePath);
        StorageFile file = await StorageFile.GetFileFromApplicationUriAsync(sourceUri);
        return await file.OpenStreamForReadAsync();
    }

    public static async Task<string> LoadText(string relativeFilePath)
    {
        string sourcePath = GetFullPath(relativeFilePath);
        if (File.Exists(sourcePath))
        {
            return await File.ReadAllTextAsync(sourcePath);
        }

        Uri sourceUri = new Uri("ms-appx:///" + relativeFilePath);
        StorageFile file = await StorageFile.GetFileFromApplicationUriAsync(sourceUri);
        return await FileIO.ReadTextAsync(file);
    }

    public static async Task<IList<string>> LoadLines(string relativeFilePath)
    {
        string fileContents = await LoadText(relativeFilePath);
        return fileContents.Split(Environment.NewLine).ToList();
    }
}
