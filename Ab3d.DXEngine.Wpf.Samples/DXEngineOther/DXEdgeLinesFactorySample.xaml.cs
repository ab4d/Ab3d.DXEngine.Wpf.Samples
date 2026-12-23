using Ab3d.Assimp;
using Ab3d.DXEngine.glTF;
using Ab3d.DXEngine.Wpf.Samples.Common;
using Ab3d.Utilities;
using Ab3d.Visuals;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Ab3d.DirectX;
using Ab3d.DirectX.Materials;
using Color = System.Windows.Media.Color;

#if SHARPDX
using Color4 = SharpDX.Color4;
#endif

namespace Ab3d.DXEngine.Wpf.Samples.DXEngineOther
{
    // This sample shows how to create static edge lines for 3D models.

    // NOTE:
    // Rendering many 3D lines with Ab3d.PowerToys and WPF 3D can be very slow because the lines need to be regenerated on the CPU on each camera or line change.
    // To efficiently render many 3D lines use Ab3d.DXEngine.
    //
    // With Ab3d.DXEngine it is also possible to render object silhouette with using edge detection post-process -
    // this renders thick edges around each object and separates the objects also on areas where there are no edges because the object is curved.
    //
    // What is more, with Ab3d.DXEngine it is possible to use depth bias that offset the 3D lines from the solid 3D models and prevents that 3D lines
    // are partially hidden by the solid model - see the "DXEngineVisuals/LineDepthBiasSample.xaml" in the Ab3d.DXEngine samples project.
    //
    //
    // ADDITIONAL NOTE: 
    // This sample also shows how to store the generated edges into binary file, so it is not needed to generate the edge lines each time the file is read.
    // The code to do that is commented in the LoadModelWithEdgeLines method below.
    //
    // It is possible to store edge lines into wpf3d file format.
    // The source code to read and write wpf3d file is available in this samples project in the Wpf3DFile folder.


    /// <summary>
    /// Interaction logic for DXEdgeLinesFactorySample.xaml
    /// </summary>
    public partial class DXEdgeLinesFactorySample : Page
    {
        private const string InitialFileName = @"Resources\Models\planetary-gear.glb";
        
        private SceneNode _loadedSceneNode;

        private SceneNodeVisual3D _readModelVisual3D;
        private SceneNodeVisual3D _edgeLinesVisual3D;

        private DXEdgeLinesFactory _edgeLinesFactory;
        
        private glTFImporter _glTfImporter;
        private ScreenSpaceLineNode _edgeLinesNode;
        private LineMaterial _edgeLineMaterial;


        public DXEdgeLinesFactorySample()
        {
            InitializeComponent();


            CacheIntermediateObjectsInfoControl.InfoText = 
@"When checked then intermediate objects that are required for edge lines generation are preserved from processing of the previous meshes.
This reduces the memory requirements and number of garbage collections.";

            ProcessDuplicatePositionsInfoControl.InfoText = 
@"When checked then the mesh is first processed so that all duplicate positions (positions that have same x, y and z coordinates) are combined.
Duplicate positions are very common because they are required to create sharp edges by defining different normals for each position.
If you are sure that your mesh does not have duplicate positions, then you can set ProcessDuplicatePositions to false to significantly improve the performance of edge generation.";
            
            ProcessPartiallyCoveredEdgesInfoControl.InfoText = 
@"When checked then the EdgeLinesFactory executes an algorithm to processes meshes that have triangle with edges 
that may have multiple connected triangles that fully or only partially covert the triangle edges.
If you are sure that the mesh have nicely defined triangles where each triangle edge is fully covered by any adjacent triangle edge (except on the outer mesh borders),
then you can set ProcessPartiallyCoveredEdges to false to significantly improve the performance of edge generation.

This CheckBox can be unchecked for the initially loaded sample model because it has only nicely generated meshes.";

            AddMeshOuterEdgesInfoControl.InfoText = @"When checked then edge lines are generated for edges that do not have any adjacent triangle and define the mesh outer edge.";


            AssimpLoader.LoadAssimpNativeLibrary();

            var dragAndDropHelper = new DragAndDropHelper(this, ".*");
            dragAndDropHelper.FileDropped += (sender, args) => LoadModelWithEdgeLines(args.FileName);

            // Add ambient light
            var ambientLight = new AmbientLight(Color.FromRgb(160, 160, 160));
            MainViewport.Children.Add(ambientLight.CreateModelVisual3D());

            
            MainDXViewportView.DXSceneInitialized += delegate(object sender, EventArgs args)
            {
                string startupFileName = AppDomain.CurrentDomain.BaseDirectory + InitialFileName;
                LoadModelWithEdgeLines(startupFileName);
            };
        }

        private void LoadModelWithEdgeLines(string fileName)
        {
            if (_glTfImporter == null)
            {
                if (MainDXViewportView.DXScene == null || MainDXViewportView.DXScene.DXDevice == null)
                    return;

                _glTfImporter = new glTFImporter(MainDXViewportView.DXScene.DXDevice);
                _glTfImporter.ConvertSimplePhysicallyBasedMaterialsToStandardMaterials = true;
                _glTfImporter.ConvertAllPhysicallyBasedMaterialsToStandardMaterials = true;
            }

            _loadedSceneNode = _glTfImporter.Import(fileName);

            _readModelVisual3D = new SceneNodeVisual3D(_loadedSceneNode);

            MainViewport.Children.Clear();
            MainViewport.Children.Add(_readModelVisual3D);

            if (_loadedSceneNode.Bounds != null)
            {
                Camera1.Distance = _loadedSceneNode.Bounds.GetDiagonalLength() * 1.5;
                Camera1.TargetPosition = _loadedSceneNode.Bounds.GetCenterPosition().ToWpfPoint3D();
            }

            CreateEdgeLines(_loadedSceneNode);
        }

        private void CreateEdgeLines(SceneNode sceneNode)
        {
            if (sceneNode == null)
                return;

            if (_edgeLinesVisual3D != null && _edgeLinesNode != null && _edgeLineMaterial != null)
            {
                MainViewport.Children.Remove(_edgeLinesVisual3D);
                _edgeLinesNode.Dispose();
                _edgeLineMaterial.Dispose();

                _edgeLinesVisual3D = null;
                _edgeLinesNode = null;
                _edgeLineMaterial = null;
            }

            // NOTES:
            // 1)
            // By using EdgeLinesFactory.GetEdgeLines we will create STATIC lines from the current readModel3D.
            // If the readModel3D is changed (any child transformation would be changed),
            // then the lines would not be correct anymore.
            // See the DynamicEdgeLinesSample to see how to create dynamic edge lines.
            // If your object will not change, then it is better to create static edge lines for performance reasons
            // (having single MultiLineVisual3D for the all the models instead of one MultiLineVisual3D for each GeometryModel3D).
            //
            // 2)
            // Multi-threading:
            // If you want to call GetEdgeLines method on background threads, you will need to call Freeze on the readModel3D 
            // (this will make the model and meshes immutable and this way they can be read on other threads).
            // You will also need to create a new EdgeLinesFactory for each thread.
            //
            // 3)
            // Below is a code that you can use to save and load the generated edge lines into a file.
            // 
            // You can use wpf3d file format to save 3D models with embedded EdgeLineIndices data (and also with PolygonIndices data).
            // The source code for wpf3d file format is available in this project under Wpf3DFile folder (see sample in this folder for more info).
            // This way you can calculate model edges in a separate application and then save that into the wpf3d file
            // so that the application that requires models with EdgeLineIndices data will not need to calculate that.
            // 
            // 4)
            // If using EdgeLinesFactory does not produce the correct edge lines, then you can try to use the old method
            // of calculating the edge lines (this may be more than 100x slower).
            // To do this uncomment the EdgeLinesFactory_old that is provided at the end of this file and use that class.
            var stopwatch = new Stopwatch();
            stopwatch.Start();

            // Create EdgeLinesFactory if it was not yet created
            // Preserving EdgeLinesFactory objects will also preserve intermediate objects and lists that are used when generating the edge lines (when CacheIntermediateObjects is true).
            if (_edgeLinesFactory == null)
                _edgeLinesFactory = new DXEdgeLinesFactory();
            
            // See tooltips at the beginning of this file for more information about the following properties.
            _edgeLinesFactory.CacheIntermediateObjects     = CacheIntermediateObjectsCheckBox.IsChecked ?? false;
            _edgeLinesFactory.ProcessDuplicatePositions    = ProcessDuplicatePositionsCheckBox.IsChecked ?? false;
            _edgeLinesFactory.ProcessPartiallyCoveredEdges = ProcessPartiallyCoveredEdgesCheckBox.IsChecked ?? false;
            _edgeLinesFactory.AddMeshOuterEdges            = AddMeshOuterEdgesCheckBox.IsChecked ?? false;

            var edgeLinePositions = _edgeLinesFactory.CreateEdgeLines(sceneNode, (float)EdgeStartAngleSlider.Value);

            stopwatch.Stop();
            TimeTextBlock.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "Edges generation time: {0:0.00} ms", stopwatch.Elapsed.TotalMilliseconds);


            // Because for complex files it may take a long time to calculate edge lines, 
            // we can use the following code to save the edge lines so next time we can load the data:
            //string edgeLinesFileName = System.IO.Path.ChangeExtension(fileName, ".edgelines");

            //// Save edge lines:
            //using (var stream = File.Open(edgeLinesFileName, FileMode.Create))
            //{
            //    using (var writer = new BinaryWriter(stream))
            //    {
            //        writer.Write(edgeLinePositions.Count);

            //        foreach (var edgeLinePosition in edgeLinePositions)
            //        {
            //            writer.Write(edgeLinePosition.X);
            //            writer.Write(edgeLinePosition.Y);
            //            writer.Write(edgeLinePosition.Z);
            //        }
            //    }
            //}

            //// Read edge lines:
            //using (var stream = File.Open(edgeLinesFileName, FileMode.Open))
            //{
            //    using (var reader = new BinaryReader(stream))
            //    {
            //        int count = reader.ReadInt32();

            //        var edgeLines = new Point3D[count];

            //        for (int i = 0; i < count; i++)
            //            edgeLines[i] = new Point3D(reader.ReadDouble(), reader.ReadDouble(), reader.ReadDouble());
            //    }
            //}


            var edgeLinesArray = edgeLinePositions.ToArray();

            _edgeLineMaterial = new LineMaterial(Color4.Black, 1) { DepthBias = 0.005f };
            _edgeLinesNode = new ScreenSpaceLineNode(positions: edgeLinesArray, isLineStrip: false, isLineClosed: false, _edgeLineMaterial, "EdgeLines");

            _edgeLinesVisual3D = new SceneNodeVisual3D(_edgeLinesNode);
            MainViewport.Children.Add(_edgeLinesVisual3D);
        }
        
        private void ShowModelCheckBox_OnChecked(object sender, RoutedEventArgs e)
        {
            if (_readModelVisual3D == null)
                return;

            _readModelVisual3D.IsVisible = ShowModelCheckBox.IsChecked ?? false;
        }

        private void ShowEdgeLinesCheckBox_OnChecked(object sender, RoutedEventArgs e)
        {
            if (_edgeLinesVisual3D == null)
                return;

            _edgeLinesVisual3D.IsVisible = ShowEdgeLinesCheckBox.IsChecked ?? false;
        }

        private void EdgeStartAngleSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!this.IsLoaded)
                return;

            CreateEdgeLines(_loadedSceneNode);
        }

        private void LineThicknessSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!this.IsLoaded || _edgeLineMaterial == null || _edgeLinesNode == null)
                return;

            _edgeLineMaterial.LineThickness = (float)LineThicknessSlider.Value;
            _edgeLinesNode.NotifySceneNodeChange(SceneNode.SceneNodeDirtyFlags.MaterialPropertiesChanged);

        }

        private void OnReloadModelChecked(object sender, RoutedEventArgs e)
        {
            if (!this.IsLoaded)
                return;

            CreateEdgeLines(_loadedSceneNode);
        }
    }
}
