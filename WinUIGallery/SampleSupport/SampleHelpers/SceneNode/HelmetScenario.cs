// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.Scenes;
using Microsoft.UI.Content;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Windows.Foundation;

partial class HelmetScenario
{
    public sealed class HelmetModelAssets : IDisposable
    {
        private readonly CompositionGraphicsDevice _graphicsDevice;
        private readonly List<IDisposable> _disposables;
        private bool _disposed;

        public HelmetModelAssets(
            CompositionGraphicsDevice graphicsDevice,
            SceneMesh mesh,
            SceneMetallicRoughnessMaterial material,
            List<IDisposable> disposables)
        {
            _graphicsDevice = graphicsDevice;
            Mesh = mesh;
            Material = material;
            _disposables = disposables;
        }

        public SceneMesh Mesh { get; }

        public SceneMetallicRoughnessMaterial Material { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            for (int i = _disposables.Count - 1; i >= 0; --i)
            {
                _disposables[i].Dispose();
            }

            _disposables.Clear();
            _graphicsDevice.Trim();
            _graphicsDevice.Dispose();
        }
    }

    public sealed class HelmetIsland : IDisposable
    {
        private readonly SceneNode _worldNode;
        private readonly List<IDisposable> _disposables;
        private bool _disposed;

        public HelmetIsland(ContentIsland island, SceneNode worldNode, List<IDisposable> disposables)
        {
            Island = island;
            _worldNode = worldNode;
            _disposables = disposables;
        }

        public ContentIsland Island { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _worldNode.Transform.StopAnimation("RotationAngleInDegrees");
            Island.Dispose();

            // Dispose SceneVisual/SceneNode hierarchy top-down (parent before child) so each parent's
            // collection teardown unlinks children while those children are still open.
            for (int i = 0; i < _disposables.Count; ++i)
            {
                _disposables[i].Dispose();
            }

            _disposables.Clear();
        }
    }

    public static async Task<HelmetModelAssets> LoadAssetsAsync(Compositor compositor)
    {
        // Reuse the shared Win2D CanvasDevice instead of creating a new D3D11/D2D1 device per model.
        CanvasDevice canvasDevice = CanvasDevice.GetSharedDevice();

        // Load all file data in parallel before allocating composition surfaces.
        Task<MemoryBuffer> vertexDataTask = SceneNodeCommon.LoadMemoryBufferFromUriAsync(
            "Assets/SceneNode/DamagedHelmet6.bin");
        Task<MemoryBuffer> normalDataTask = SceneNodeCommon.LoadMemoryBufferFromUriAsync(
            "Assets/SceneNode/DamagedHelmet7.bin");
        Task<MemoryBuffer> texCoordDataTask = SceneNodeCommon.LoadMemoryBufferFromUriAsync(
            "Assets/SceneNode/DamagedHelmet8.bin");
        Task<MemoryBuffer> indexDataTask = SceneNodeCommon.LoadMemoryBufferFromUriAsync(
            "Assets/SceneNode/DamagedHelmet9.bin");

        Task<CanvasBitmap> canvasBitmap0Task = SceneNodeCommon.LoadIntoCanvasBitmap(
            canvasDevice, "Assets/SceneNode/DamagedHelmet1.bmp");
        Task<CanvasBitmap> canvasBitmap1Task = SceneNodeCommon.LoadIntoCanvasBitmap(
            canvasDevice, "Assets/SceneNode/DamagedHelmet2.bmp");
        Task<CanvasBitmap> canvasBitmap2Task = SceneNodeCommon.LoadIntoCanvasBitmap(
            canvasDevice, "Assets/SceneNode/DamagedHelmet3.bmp");
        Task<CanvasBitmap> canvasBitmap3Task = SceneNodeCommon.LoadIntoCanvasBitmap(
            canvasDevice, "Assets/SceneNode/DamagedHelmet4.bmp");
        Task<CanvasBitmap> canvasBitmap4Task = SceneNodeCommon.LoadIntoCanvasBitmap(
            canvasDevice, "Assets/SceneNode/DamagedHelmet5.bmp");

        try
        {
            await Task.WhenAll(
                vertexDataTask,
                normalDataTask,
                texCoordDataTask,
                indexDataTask,
                canvasBitmap0Task,
                canvasBitmap1Task,
                canvasBitmap2Task,
                canvasBitmap3Task,
                canvasBitmap4Task);
        }
        catch
        {
            if (vertexDataTask.IsCompletedSuccessfully) vertexDataTask.Result.Dispose();
            if (normalDataTask.IsCompletedSuccessfully) normalDataTask.Result.Dispose();
            if (texCoordDataTask.IsCompletedSuccessfully) texCoordDataTask.Result.Dispose();
            if (indexDataTask.IsCompletedSuccessfully) indexDataTask.Result.Dispose();
            if (canvasBitmap0Task.IsCompletedSuccessfully) canvasBitmap0Task.Result.Dispose();
            if (canvasBitmap1Task.IsCompletedSuccessfully) canvasBitmap1Task.Result.Dispose();
            if (canvasBitmap2Task.IsCompletedSuccessfully) canvasBitmap2Task.Result.Dispose();
            if (canvasBitmap3Task.IsCompletedSuccessfully) canvasBitmap3Task.Result.Dispose();
            if (canvasBitmap4Task.IsCompletedSuccessfully) canvasBitmap4Task.Result.Dispose();
            throw;
        }

        using MemoryBuffer vertexData = vertexDataTask.Result;
        using MemoryBuffer normalData = normalDataTask.Result;
        using MemoryBuffer texCoordData = texCoordDataTask.Result;
        using MemoryBuffer indexData = indexDataTask.Result;
        using CanvasBitmap canvasBitmap0 = canvasBitmap0Task.Result;
        using CanvasBitmap canvasBitmap1 = canvasBitmap1Task.Result;
        using CanvasBitmap canvasBitmap2 = canvasBitmap2Task.Result;
        using CanvasBitmap canvasBitmap3 = canvasBitmap3Task.Result;
        using CanvasBitmap canvasBitmap4 = canvasBitmap4Task.Result;

        List<IDisposable> disposables = [];
        CompositionGraphicsDevice? graphicsDevice = null;

        try
        {
            graphicsDevice = CanvasComposition.CreateCompositionGraphicsDevice(
                compositor, canvasDevice);

            // Generate mipmaps from the bitmaps, tracking both the mipmap surfaces and every
            // level's CompositionDrawingSurface so all GPU surfaces are explicitly released on unload.
            CompositionMipmapSurface mipmap0 = SceneNodeCommon.LoadMipmapFromBitmap(graphicsDevice, canvasBitmap0, disposables);
            CompositionMipmapSurface mipmap1 = SceneNodeCommon.LoadMipmapFromBitmap(graphicsDevice, canvasBitmap1, disposables);
            CompositionMipmapSurface mipmap2 = SceneNodeCommon.LoadMipmapFromBitmap(graphicsDevice, canvasBitmap2, disposables);
            CompositionMipmapSurface mipmap3 = SceneNodeCommon.LoadMipmapFromBitmap(graphicsDevice, canvasBitmap3, disposables);
            CompositionMipmapSurface mipmap4 = SceneNodeCommon.LoadMipmapFromBitmap(graphicsDevice, canvasBitmap4, disposables);

            SceneMesh mesh = SceneMesh.Create(compositor);
            disposables.Add(mesh);
            mesh.PrimitiveTopology = DirectXPrimitiveTopology.TriangleList;
            mesh.FillMeshAttribute(SceneAttributeSemantic.Vertex, DirectXPixelFormat.R32G32B32Float, vertexData);
            mesh.FillMeshAttribute(SceneAttributeSemantic.Normal, DirectXPixelFormat.R32G32B32Float, normalData);
            mesh.FillMeshAttribute(SceneAttributeSemantic.TexCoord0, DirectXPixelFormat.R32G32Float, texCoordData);
            mesh.FillMeshAttribute(SceneAttributeSemantic.Index, DirectXPixelFormat.R16UInt, indexData);

            SceneSurfaceMaterialInput baseColorInput = SceneNodeCommon.CreateMaterialInput(compositor, mipmap0);
            disposables.Add(baseColorInput);

            SceneSurfaceMaterialInput metallicRoughnessInput = SceneNodeCommon.CreateMaterialInput(compositor, mipmap1);
            disposables.Add(metallicRoughnessInput);

            SceneSurfaceMaterialInput normalInput = SceneNodeCommon.CreateMaterialInput(compositor, mipmap2);
            disposables.Add(normalInput);

            SceneSurfaceMaterialInput occlusionInput = SceneNodeCommon.CreateMaterialInput(compositor, mipmap3);
            disposables.Add(occlusionInput);

            SceneSurfaceMaterialInput emissiveInput = SceneNodeCommon.CreateMaterialInput(compositor, mipmap4);
            disposables.Add(emissiveInput);

            SceneMetallicRoughnessMaterial material = SceneMetallicRoughnessMaterial.Create(compositor);
            disposables.Add(material);
            material.BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 1.0f);
            material.BaseColorInput = baseColorInput;
            material.RoughnessFactor = 1.0f;
            material.MetallicFactor = 1.0f;
            material.MetallicRoughnessInput = metallicRoughnessInput;
            material.NormalScale = 1.0f;
            material.NormalInput = normalInput;
            material.OcclusionStrength = 1.0f;
            material.OcclusionInput = occlusionInput;
            material.AlphaMode = SceneAlphaMode.Opaque;
            material.IsDoubleSided = false;
            material.EmissiveFactor = new Vector3(1.0f, 1.0f, 1.0f);
            material.EmissiveInput = emissiveInput;

            HelmetModelAssets assets = new(graphicsDevice, mesh, material, disposables);
            graphicsDevice = null;
            return assets;
        }
        finally
        {
            if (graphicsDevice is not null)
            {
                for (int i = disposables.Count - 1; i >= 0; --i)
                {
                    disposables[i].Dispose();
                }

                graphicsDevice.Trim();
            }

            graphicsDevice?.Dispose();
        }
    }

    public static HelmetIsland CreateIsland(Compositor compositor, HelmetModelAssets assets)
    {
        List<IDisposable> disposables = [];

        try
        {
            SceneVisual sceneVisual = SceneVisual.Create(compositor);
            disposables.Add(sceneVisual);
            sceneVisual.RelativeOffsetAdjustment = new Vector3(0.5f, 0.5f, 0.0f);

            SceneNode worldNode = SceneNode.Create(compositor);
            disposables.Add(worldNode);
            sceneVisual.Root = worldNode;

            ScalarKeyFrameAnimation rotateAngleAnimation = compositor.CreateScalarKeyFrameAnimation();
            disposables.Add(rotateAngleAnimation);
            rotateAngleAnimation.InsertKeyFrame(0.0f, 0.0f);
            rotateAngleAnimation.InsertKeyFrame(0.5f, 360.0f);
            rotateAngleAnimation.InsertKeyFrame(1.0f, 0.0f);
            rotateAngleAnimation.Duration = TimeSpan.FromSeconds(15);
            rotateAngleAnimation.IterationBehavior = AnimationIterationBehavior.Forever;
            worldNode.Transform.RotationAxis = new Vector3(0, 1, 0);
            worldNode.Transform.StartAnimation("RotationAngleInDegrees", rotateAngleAnimation);

            SceneNode sceneNode0 = SceneNode.Create(compositor);
            disposables.Add(sceneNode0);
            sceneNode0.Transform.Scale = new Vector3(170);
            sceneNode0.Transform.Orientation = new Quaternion(0.70710683f, 0.0f, 0.0f, 0.70710683f);
            worldNode.Children.Add(sceneNode0);

            SceneNode sceneNodeForTheGLTFMesh0 = SceneNode.Create(compositor);
            disposables.Add(sceneNodeForTheGLTFMesh0);
            sceneNode0.Children.Add(sceneNodeForTheGLTFMesh0);

            SceneMeshRendererComponent renderComponent0 = SceneMeshRendererComponent.Create(compositor);
            disposables.Add(renderComponent0);
            renderComponent0.Mesh = assets.Mesh;
            renderComponent0.Material = assets.Material;
            renderComponent0.UVMappings["BaseColorInput"] = SceneAttributeSemantic.TexCoord0;
            renderComponent0.UVMappings["MetallicRoughnessInput"] = SceneAttributeSemantic.TexCoord0;
            renderComponent0.UVMappings["NormalInput"] = SceneAttributeSemantic.TexCoord0;
            renderComponent0.UVMappings["OcclusionInput"] = SceneAttributeSemantic.TexCoord0;
            renderComponent0.UVMappings["EmissiveInput"] = SceneAttributeSemantic.TexCoord0;
            sceneNodeForTheGLTFMesh0.Components.Add(renderComponent0);

            ContentIsland island = ContentIsland.Create(sceneVisual);
            return new HelmetIsland(island, worldNode, disposables);
        }
        catch
        {
            for (int i = 0; i < disposables.Count; ++i)
            {
                disposables[i].Dispose();
            }

            throw;
        }
    }
}
