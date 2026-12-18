// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.Scenes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Streams;
using WinRT;
using WinUIGallery.Helpers;

partial class SceneNodeCommon
{
    public static CompositionMipmapSurface LoadMipmapFromBitmap(
        CompositionGraphicsDevice graphicsDevice,
        CanvasBitmap canvasBitmap,
        ICollection<IDisposable>? disposables = null)
    {
        SizeInt32 size = new(2048, 2048);
        CompositionMipmapSurface mipmapSurface = graphicsDevice.CreateMipmapSurface(
            size,
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            DirectXAlphaMode.Premultiplied);
        disposables?.Add(mipmapSurface);

        Rect drawDestRect = new(0, 0, size.Width, size.Height);
        Rect drawSourceRect = new(0, 0, size.Width, size.Height);
        for (uint level = 0; level < mipmapSurface.LevelCount; ++level)
        {
            // Draw the image to the surface
            CompositionDrawingSurface drawingSurface = mipmapSurface.GetDrawingSurfaceForLevel(level);
            disposables?.Add(drawingSurface);

            using (CanvasDrawingSession session = CanvasComposition.CreateDrawingSession(drawingSurface))
            {
                session.Clear(Windows.UI.Color.FromArgb(0, 0, 0, 0));
                session.DrawImage(canvasBitmap, drawDestRect, drawSourceRect);
            }

            drawDestRect = new Rect(0, 0, drawDestRect.Width / 2, drawDestRect.Height / 2);
        }

        return mipmapSurface;
    }

    public static SceneSurfaceMaterialInput CreateMaterialInput(
        Compositor compositor,
        CompositionMipmapSurface mipmap)
    {
        SceneSurfaceMaterialInput materialInput = SceneSurfaceMaterialInput.Create(compositor);
        materialInput.Surface = mipmap;
        materialInput.BitmapInterpolationMode =
            CompositionBitmapInterpolationMode.MagLinearMinLinearMipLinear;

        materialInput.WrappingUMode = SceneWrappingMode.Repeat;
        materialInput.WrappingVMode = SceneWrappingMode.Repeat;

        return materialInput;
    }

    public static async Task<MemoryBuffer> LoadMemoryBufferFromUriAsync(string relativePath)
    {
        if (NativeMethods.IsAppPackaged)
        {
            Uri baseUri = new Uri("ms-appx:///");
            Uri uri = new Uri(baseUri, relativePath);
            var file = await StorageFile.GetFileFromApplicationUriAsync(uri);
            var buffer = await FileIO.ReadBufferAsync(file);

            return CopyToMemoryBuffer(buffer);
        }
        else
        {
            string fullPath = Path.Join(AppContext.BaseDirectory, relativePath);

            // The StorageFile API doesn't like forward slashes.
            fullPath = fullPath.Replace("/", "\\");

            StorageFile file = await StorageFile.GetFileFromPathAsync(fullPath);
            IBuffer buffer = await FileIO.ReadBufferAsync(file);
            return CopyToMemoryBuffer(buffer);
        }
    }

    public static async Task<CanvasBitmap> LoadIntoCanvasBitmap(ICanvasResourceCreator creator, string relativePath)
    {
        if (NativeMethods.IsAppPackaged)
        {
            Uri baseUri = new Uri("ms-appx:///");
            return await CanvasBitmap.LoadAsync(
                creator, new Uri(baseUri, relativePath));
        }
        else
        {
            string fullPath = Path.Join(AppContext.BaseDirectory, relativePath).Replace("/", "\\");
            return await CanvasBitmap.LoadAsync(creator, fullPath);
        }
    }

    public static MemoryBuffer CopyToMemoryBuffer(IBuffer buffer)
    {
        using DataReader dataReader = DataReader.FromBuffer(buffer);

        MemoryBuffer memBuffer = new(buffer.Length);
        using IMemoryBufferReference memBufferRef = memBuffer.CreateReference();
        IMemoryBufferByteAccess memBufferByteAccess = memBufferRef.As<IMemoryBufferByteAccess>();

        unsafe
        {
            byte* bytes = null;
            uint capacity;
            memBufferByteAccess.GetBuffer(&bytes, &capacity);

            for (int i = 0; i < capacity; ++i)
            {
                bytes[i] = dataReader.ReadByte();
            }
        }

        return memBuffer;
    }

    public static MemoryBuffer CopyToMemoryBuffer(byte[] a)
    {
        MemoryBuffer mb = new((uint)a.Length);
        using IMemoryBufferReference mbr = mb.CreateReference();
        IMemoryBufferByteAccess mba = mbr.As<IMemoryBufferByteAccess>();
        unsafe
        {
            byte* bytes = null;
            uint capacity;
            mba.GetBuffer(&bytes, &capacity);
            for (int i = 0; i < capacity; ++i)
            {
                bytes[i] = a[i];
            }
        }

        return mb;
    }

    [ComImport,
    Guid("5b0d3235-4dba-4d44-865e-8f1d0e4fd04d"),
    InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMemoryBufferByteAccess
    {
        unsafe void GetBuffer(byte** bytes, uint* capacity);
    }
}
