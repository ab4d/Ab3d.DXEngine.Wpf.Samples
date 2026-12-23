using System;
using System.Windows;
using System.Windows.Controls;
using Ab3d.DXEngine.Wpf.Samples.Common;
using Ab3d.DirectX;
using Ab3d.DXEngine.IfcLite;
using System.Threading.Tasks;
using Ab3d.DirectX.Materials;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Ab3d.Utilities;
using Ab3d.Visuals;

#if SHARPDX
using SharpDX;
using Matrix = SharpDX.Matrix;
#else
using System.Numerics;
#endif

// This sample shows how to import 3D models from the ifc files.
//
// To do this the sample is using Ab3d.DXEngine.IfcLite library that can use the native IFClite library from https://github.com/ab4d/ifc-lite.
// This is a forked library from the original IFClite from https://github.com/LTplus-AG/ifc-lite.
// The forked code adds additional functions that provide support for getting the mesh data directly from the native memory.
// If the native library from the original code is used, then only ImportAsJson method is supported that reads the ifc file
// and returns a json string with all the data for the 3D models.
//
// The compiled versions for Windows x64 is available in the lib/ifc_lite folder.

// NOTE: Ab3d.DXEngine.IfcImporter is supported only for .Net 8 and greater!

namespace Ab3d.DXEngine.Wpf.Samples.DXEngineOther
{
    /// <summary>
    /// Interaction logic for IfcImporterSample.xaml
    /// </summary>
    public partial class IfcImporterSample : Page
    {
        private const string InitialFileName = @"Resources\Models\Ifc4_SampleHouse.ifc";
        
        private string _lastImportedFileName;
        private int _ifcMeshesCount;
        private string _ifcSpaces;
        private bool _isTwoSidedMaterial;

        private bool _isLoadingIfcFile;    
    
        private SceneNode _importedGroupNode;
        private SceneNode _lastHitObject;
        private BoundingBox _importedObjectBoundingBox;
        private ScreenSpaceLineNode _edgeLinesNode;
        private SceneNodeVisual3D _edgeLinesVisual3D;
        
        private ModelVisual3D _importedModelVisual3D;
        private Model3DGroup _importedModel3DGroup;
        private MultiLineVisual3D _edgeMultiLineVisual3D;

        private Dictionary<SceneNode, IfcMesh> _ifcMeshesDictionary = new ();

        public IfcImporterSample()
        {
            InitializeComponent();

            if (Environment.Is64BitProcess)
            {
                InitializeIfcLiteLibrary();

                var dragAndDropHelper = new DragAndDropHelper(this, ".ifc");
                dragAndDropHelper.FileDropped += (sender, args) => LoadModel(args.FileName);


                MainDXViewportView.DXSceneInitialized += delegate(object sender, EventArgs args)
                {
                    var fileName = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, InitialFileName);
                    LoadModel(fileName);
                };

                this.PreviewMouseMove += delegate(object sender, MouseEventArgs args)
                {
                    if (HitTestingCheckBox.IsChecked ?? false)
                    {
                        var position = args.GetPosition(this);
                        ProcessPointerMove(position);
                    }
                };
            }
            else
            {
                InfoTextBox.Text = "IfcImporter works only\nin 64-bit applications.";
                InfoTextBox.Foreground = Brushes.Red;
                LoadButton.IsEnabled = false;
            }

            // IMPORTANT:
            // It is very important to call Dispose method on DXSceneView after the control is not used anymore (see help file for more info)
            this.Unloaded += (sender, args) => MainDXViewportView.Dispose();
        }

        private void InitializeIfcLiteLibrary()
        {
            // Calling Initialize will try to load default ifl-light library.
            // If this does not succeed, then an exception is thrown.
            //IfcLiteLibrary.Instance.Initialize();

            // We have more options when using TryInitialize 
            var libraryFilePath = IfcLiteLibrary.Instance.GetDefaultLibraryPath();
            bool success = IfcLiteLibrary.Instance.TryInitialize(libraryFilePath);

            if (!success)
            {
                // When we are not able to initialize IfcLite library, the reason for failure is written to InitializationFailedReason property.
                MessageBox.Show(IfcLiteLibrary.Instance.InitializationFailedReason!);
                return;
            }

            //
            // Success
            //

            // Show used IFClite native version
            IfcInfoTextBlock.Text = $"IfcImporter uses a native IFClite library v{IfcLiteLibrary.Instance.GetIfcLiteVersionText()} to read the ifc file. See comments in the code for more info.\nDrag and drop .ifc file to open it.";


            // Usually we want to use the native ifc-lite library that is updated so it has custom functions that 
            // can be used to read geometry mesh directly from the library's memory (see https://github.com/ab4d/ifc-lite)
            // If instead, an unchanged ifc-light library is used, then we can only use ImportAsJson method that returns json string.
            // In this case the IfcLiteLibrary.Instance.IsDirectMeshAccessSupported is false

            if (!IfcLiteLibrary.Instance.IsDirectMeshAccessSupported)
                MessageBox.Show("IFClite library loaded but because this build does not include the\nadded function to directly access geometry mesh.\nUsing ImportAsJson method instead.");
        }

        private void LoadModel(string fileName)
        {
            if (!IfcLiteLibrary.Instance.IsInitialized || _isLoadingIfcFile)
                return;
            
            DisposeEdgeLines();
            MainViewport.Children.Clear();

            _ifcSpaces = "";
            _ifcMeshesCount = 0;
            _importedModel3DGroup = null;

            // Add ambient light
            var ambientLight = new System.Windows.Media.Media3D.AmbientLight(System.Windows.Media.Color.FromRgb(60, 60, 60));
            var ambientLightVisual3D = new ModelVisual3D();
            ambientLightVisual3D.Content = ambientLight;
            MainViewport.Children.Add(ambientLightVisual3D);


            if (Model3DGroupRadioButton.IsChecked ?? false)
            {
                _importedModelVisual3D = new ModelVisual3D();

                // Add transformation that will convert Z up to Y up (because WPF 3D uses Y up)
                _importedModelVisual3D.Transform = new MatrixTransform3D(new Matrix3D(1, 0, 0, 0,
                                                                                      0, 0,-1, 0,
                                                                                      0, 1, 0, 0,
                                                                                      0, 0, 0, 1));

                MainViewport.Children.Add(_importedModelVisual3D);
            }
            else
            {
                _importedGroupNode = new SceneNode("IfcObjects");

                // Add transformation that will convert Z up to Y up (because WPF 3D uses Y up)
                _importedGroupNode.Transform = new Transformation(new Matrix(1, 0, 0, 0,
                                                                             0, 0, -1, 0,
                                                                             0, 1, 0, 0,
                                                                             0, 0, 0, 1));

                var sceneNodeVisual3D = new SceneNodeVisual3D(_importedGroupNode);
                MainViewport.Children.Add(sceneNodeVisual3D);
            }


            _isTwoSidedMaterial = IsTwoSidedMaterialCheckBox.IsChecked ?? false;

            try
            {
                // Create IfcImporter object and set import properties (here the values are set to the default options)
                var ifcImporter = new IfcImporter()
                {
                    // Elements in the first batch (default: 20 for faster first triangles).
                    InitialBatchSize = 50,

                    // Elements in subsequent batches (default: 50).
                    ThroughputBatchSize = 200,

                    // When true (default) sort walls/slabs first so the most visible geometry arrives earliest.
                    FastFirstBatch = true,

                    // False: skip IFC property-set parsing (faster). True (default): include properties.
                    IncludeProperties = true,

                    // False: skip presentation-layer names. True (default): include layer names.
                    IncludePresentationLayers = true,

                    // Opening filter mode.
                    OpeningFilterMode = OpeningFilterModes.Default,

                    // Tessellation quality
                    TessellationQuality = TessellationQualities.Default
                };


                // We can use the Import method to get the imported objects as GroupNode:
                //var importedGroupNode = ifcImporter.Import(fileName);

                // But here we use LoadIfcGeometry (or ImportAsJson and IfcObject.Create) to get a ifcObject.
                // This way we can access additional ifc mesh properties

                if (BatchImportRadioButton.IsChecked ?? false)
                {
                    _isLoadingIfcFile = true; // This will be set to false in OnIfcModelMetadataReceived
                    
                    // To use batch import, we set IfcMeshBatchReceived and IfcModelMetadataReceived callbacks.
                    // The first is called on each batch of meshes, the second is called when the whole model is loaded.
                    // The batches are controller by ifcImporter.InitialBatchSize, ifcImporter.ThroughputBatchSize and ifcImporter.FastFirstBatch. 
                    ifcImporter.IfcMeshBatchReceived = OnIfcMeshBatchReceived;
                    ifcImporter.IfcModelMetadataReceived = OnIfcModelMetadataReceived;

                    Task.Run(() =>
                    {
                        try
                        {
                            ifcImporter.LoadIfcGeometry(fileName);
                        }
                        catch
                        {
                            _isLoadingIfcFile = false;
                        }
                    });
                }
                else if (SceneNodeRadioButton.IsChecked ?? false)
                {
                    // ImportSceneNode method returns imported 3D models in a DXEngine's SceneNode object
                    // that groups MeshObjectNode (each created from one IfcMesh object).
                    var importedSceneNode = ifcImporter.ImportSceneNode(fileName);
                    _importedGroupNode.AddChild(importedSceneNode);

                    CompleteLoadingIfcFile(); // Update camera and show edge lines

                    // Importing as GroupNode does not provide the ifcObject, so we cannot get the additional object info and spaces count.
                    InfoTextBox.Text = $"{importedSceneNode.ChildNodesCount} MeshObjectNode objects loaded from\n{System.IO.Path.GetFileName(fileName)} file";

                    // We could also call ifcImporter.LoadIfcGeometry method on the main thread.
                    // The method returns the fully loaded ifcObject.
                    // We will not process the mesh batches as they are loaded from ifc file, so set IfcMeshBatchReceived to null.
                    //ifcImporter.IfcMeshBatchReceived = null; 
                    //ifcImporter.IfcModelMetadataReceived = null;
                    //var ifcObject = ifcImporter.LoadIfcGeometry(fileName);
                    //ShowIfcObject(ifcObject, _importedGroupNode);
                }
                else if (Model3DGroupRadioButton.IsChecked ?? false)
                {
                    _importedModel3DGroup = ifcImporter.ImportModel3DGroup(fileName);
                    var importedModelVisual3D = _importedModel3DGroup.CreateModelVisual3D();

                    _importedModelVisual3D.Children.Add(importedModelVisual3D);

                    CompleteLoadingIfcFile(); // Update camera and show edge lines

                    InfoTextBox.Text = $"{_importedModel3DGroup.Children.Count} GeometryModel3D objects loaded from\n{System.IO.Path.GetFileName(fileName)} file";
                }
                else // if (JsonImportRadioButton.IsChecked ?? false)
                {
                    var json = ifcImporter.ImportAsJson(fileName);
                    var ifcObject = IfcObject.Create(json);

                    ShowIfcObject(ifcObject, _importedGroupNode);
                    
                    CompleteLoadingIfcFile(); // Update camera and show edge lines

                    InfoTextBox.Text = $"{System.IO.Path.GetFileName(fileName)} file loaded\ninto json string with {json.Length:N0} characters\nthat is converted into MeshObjectNode\nobjects.";
                }

                _lastImportedFileName = fileName;
            }
            catch (Exception e)
            {
                MessageBox.Show("Error loading file:\r\n" + fileName + "\r\n\r\n" + e.Message);
            }
        }

            
        private void OnIfcModelMetadataReceived(string json)
        {
            _isLoadingIfcFile = false; // file loaded

            Dispatcher.Invoke(() =>
            {
                if (!this.IsLoaded) // If this sample is already disposed then return
                    return;

                CompleteLoadingIfcFile();
            });
        }

        private void OnIfcMeshBatchReceived(List<IfcMesh> ifcMeshList)
        {
            Dispatcher.Invoke(() =>
            {
                if (!this.IsLoaded) // If this sample is already disposed then return
                    return;

                var groupNode = new SceneNode();

                foreach (var ifcMesh in ifcMeshList)
                {
                    var meshModelNode = ProcessIfcMesh(ifcMesh);

                    if (meshModelNode != null)
                        groupNode.AddChild(meshModelNode);
                }

                _importedGroupNode.AddChild(groupNode);
                
                UpdateCamera(); // Update camera as the model loads
            });
        }

        private void ShowIfcObject(IfcObject ifcObject, SceneNode groupNode)
        {
            foreach (var ifcMesh in ifcObject.Meshes)
            {
                var meshModelNode = ProcessIfcMesh(ifcMesh);
                    
                if (meshModelNode != null)
                    groupNode.AddChild(meshModelNode);
            }
        }

        private MeshObjectNode ProcessIfcMesh(IfcMesh ifcMesh)
        {
            _ifcMeshesCount ++;
            
            // Skip showing IfcSpace model as it represents a bounded area or volume—such as a room, corridor, or functional zone—within a building or site structure.
            // But save the names of all IfcSpaces.
            // NOTE that ifcMesh with IfcSpace type usually defines many additional properties in the ifcMesh.PropertiesJson
            if (ifcMesh.IfcType == "IfcSpace")  
            {
                _ifcSpaces += ifcMesh.Name + "\n";
                return null;
            }

            if (Array.IndexOf(IfcImporter.HiddenIfcTypes, ifcMesh.IfcType) != -1) // Skip showing ifc types that do not represent physical objects (e.g. IfcSpace, IfcOpeningElement, IfcVirtualElement, ...)
                return null;


            var mesh = new SimpleMesh<PositionNormalTexture>(ifcMesh.Vertices, ifcMesh.TriangleIndices, InputLayoutType.Position | InputLayoutType.Normal | InputLayoutType.TextureCoordinate, ifcMesh.Name);
            mesh.CalculateBounds();

            BoundingBox meshBoundingBox;
            if (mesh.Bounds != null)
                meshBoundingBox = mesh.Bounds.BoundingBox;
            else
                meshBoundingBox = new BoundingBox();

            var material = new StandardMaterial(ifcMesh.Color.ToColor3(), ifcMesh.Color.Alpha)
            {
                IsTwoSided = _isTwoSidedMaterial,
                HasTransparency = ifcMesh.Color.Alpha < 1
            };

            var meshModelNode = new MeshObjectNode(mesh, material, ifcMesh.Name);

            if (ifcMesh.OriginVector3 != Vector3.Zero)
            {
                meshModelNode.Transform = new Transformation(Matrix.Translation(ifcMesh.OriginVector3.X, ifcMesh.OriginVector3.Y, ifcMesh.OriginVector3.Z));

                if (mesh.Bounds != null)
                    meshBoundingBox = new BoundingBox(meshBoundingBox.Minimum + ifcMesh.OriginVector3, meshBoundingBox.Maximum + ifcMesh.OriginVector3);
            }

            _ifcMeshesDictionary.Add(meshModelNode, ifcMesh);

            mesh.CalculateBounds();
            if (mesh.Bounds != null)
                _importedObjectBoundingBox = BoundingBox.Merge(_importedObjectBoundingBox, meshBoundingBox);

            return meshModelNode;
        }


        
        private void CompleteLoadingIfcFile()
        {
            UpdateShownLines();
            UpdateCamera();
            UpdateIfcInfoText();
        }

        private void UpdateCamera()
        {
            var minimum = _importedObjectBoundingBox.Minimum;
            var maximum = _importedObjectBoundingBox.Maximum;

            float sizeX = maximum.X - minimum.X;
            float sizeY = maximum.Y - minimum.Y;
            float sizeZ = maximum.Z - minimum.Z;

            var diagonalLength = (float)Math.Sqrt(sizeX * sizeX + sizeY * sizeY + sizeZ * sizeZ);

            if (diagonalLength > 0)
            {
                Camera1.Distance = diagonalLength * 1.5;

                var center = minimum + new Vector3(sizeX / 2, sizeY / 2, sizeZ / 2);
                Camera1.TargetPosition = center.ToWpfPoint3D();
            }
        }

        private void UpdateShownLines()
        {
            DisposeEdgeLines();

            if (_importedGroupNode != null && _importedGroupNode.ChildNodesCount > 0 && (ShowEdgeLinesCheckBox.IsChecked ?? false))
            {
                var dxEdgeLinesFactory = new DXEdgeLinesFactory();
                var edgeLinePositions = dxEdgeLinesFactory.CreateEdgeLines(_importedGroupNode, edgeStartAngleInDegrees: 15);

                var edgeLinesArray = edgeLinePositions.ToArray();

                var lineMaterial = new LineMaterial(Color4.Black, 1) { DepthBias = 0.005f };
                _edgeLinesNode = new ScreenSpaceLineNode(positions: edgeLinesArray, isLineStrip: false, isLineClosed: false, lineMaterial, "EdgeLines");

                _edgeLinesVisual3D = new SceneNodeVisual3D(_edgeLinesNode);
                MainViewport.Children.Add(_edgeLinesVisual3D);
            }
            else if (_importedModel3DGroup != null) // Imported as WPF's Model3DGruop and GeometryModel3D
            {
                var edgeLinesFactory = new EdgeLinesFactory();
                var edgeLinePositions = edgeLinesFactory.GetEdgeLines(_importedModel3DGroup, edgeStartAngleInDegrees: 15);

                _edgeMultiLineVisual3D = new MultiLineVisual3D("EdgeLines")
                {
                    Positions = edgeLinePositions,
                    LineColor = Colors.Black,
                    LineThickness = 1,
                };

                _edgeMultiLineVisual3D.SetDXAttribute(DXAttributeType.LineDepthBias, 0.005f);
                
                // Add to _importedModelVisual3D and not to MainViewport.Children so we also use the Z up coordinate system transformation
                _importedModelVisual3D.Children.Add(_edgeMultiLineVisual3D);
            }
        }

        private void DisposeEdgeLines()
        {
            if (_edgeLinesNode != null && _edgeLinesVisual3D != null)
            {
                MainViewport.Children.Remove(_edgeLinesVisual3D);
                _edgeLinesNode.Dispose();
                _edgeLinesNode = null;
                _edgeLinesVisual3D = null;
            }
        }

        private void UpdateIfcInfoText()
        {
            InfoTextBox.Text = $"IFC meshes count: {_ifcMeshesCount}\n\nIFC Spaces:\n{_ifcSpaces}";
        }

        private void ProcessPointerMove(System.Windows.Point pointerPosition)
        {
            var dxScene = MainDXViewportView.DXScene;

            if (dxScene == null) // NO DXEngine rendering
                return;

            var pickRay = dxScene.GetRayFromCamera((int)pointerPosition.X, (int)pointerPosition.Y);
            var hitResult = dxScene.GetClosestHitObject(pickRay);

            var hitObject = hitResult?.HitSceneNode;

            if (hitObject == _lastHitObject)
                return;

                
            string hitInfoText;
                
            if (hitObject != null)
            {
                hitInfoText = "Hit object:\n" + hitObject.Name;
                
                if (_ifcMeshesDictionary.TryGetValue(hitObject, out var ifcMesh))
                    hitInfoText += $"\n\nIFC properties:\nId: {ifcMesh.Id}\nGlobalId: {ifcMesh.GlobalId}\nType: {ifcMesh.IfcType}\nPresentationLayer: {ifcMesh.PresentationLayerName}\nMaterialName: {ifcMesh.MaterialName}\nPropertiesJson: {(ifcMesh.PropertiesJson ?? "")}";

                _lastHitObject = hitObject;
            }
            else
            {
                hitInfoText = "No object hit";
                _lastHitObject = null;
            }

            InfoTextBox.Text = hitInfoText;
        }

        private void ReloadCurrentFile(object seder, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_lastImportedFileName))
                LoadModel(_lastImportedFileName);
        }

        private void LoadButton_OnClick(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog();
            openFileDialog.InitialDirectory = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources\\Models");

            openFileDialog.Filter = "IFC file (*.ifc)|*.ifc";
            openFileDialog.Title = "Select IFC file";

            if ((openFileDialog.ShowDialog() ?? false) && !string.IsNullOrEmpty(openFileDialog.FileName))
                LoadModel(openFileDialog.FileName);
        }

        private void ShowEdgeLinesCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (ShowEdgeLinesCheckBox.IsChecked ?? false)
            {
                if (_edgeLinesVisual3D == null && _edgeMultiLineVisual3D == null)
                {
                    UpdateShownLines();
                }
                else
                {
                    if (_edgeLinesVisual3D != null)
                        _edgeLinesVisual3D.IsVisible = true;
                    
                    if (_edgeMultiLineVisual3D != null)
                        _edgeMultiLineVisual3D.IsVisible = true;
                }
            }
            else
            {
                if (_edgeLinesVisual3D != null)
                    _edgeLinesVisual3D.IsVisible = false;
                
                if (_edgeMultiLineVisual3D != null)
                    _edgeMultiLineVisual3D.IsVisible = false;
            }
        }
    }
}