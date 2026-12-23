using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Ab3d.Common;
using Ab3d.Controls;
using Ab3d.Visuals;

namespace Ab3d.DXEngine.Wpf.Samples.PowerToysOther
{
    /// <summary>
    /// Interaction logic for CustomRotationMarkerSample.xaml
    /// </summary>
    public partial class CustomRotationMarkerSample : Page
    {
        private MouseCameraController _standardMouseCameraController;
        private HorizontalPositionMarkerVisual3D _customHorizontalPositionMarkerVisual3D;

        private CustomCameraTargetPositionAdorner _customCameraTargetPositionAdorner;
        private CameraTargetPositionAdorner _adjustedCameraTargetPositionAdorner;

        public CustomRotationMarkerSample()
        {
            InitializeComponent();


            _standardMouseCameraController = new MouseCameraController
            {
                TargetCamera = Camera1,
                EventsSourceElement = ViewportBorder,
                RotateCameraConditions = MouseCameraController.MouseAndKeyboardConditions.LeftMouseButtonPressed,
                MoveCameraConditions = MouseCameraController.MouseAndKeyboardConditions.LeftMouseButtonPressed | MouseCameraController.MouseAndKeyboardConditions.ControlKey,
                ZoomMode = MouseCameraController.CameraZoomMode.MousePosition,
                RotateAroundMousePosition = true,
                
                // In this sample we show 3D rotation marker by default
                //
                // PERFORMANCE NOTE for Ab3d.DXEngine:
                // When using HorizontalPositionMarkerVisual3D in Ab3d.DXEngine and when ShowRotationAngle is true (by default),
                // then this can decrease performance because when the camera is changed, the last recorded DirectX command list
                // cannot be rendered again because the rotation angle circle mesh is changed. This reduces the performance
                // during camera rotation. To avoid this, set ShowRotationAngle to false.
                ShowRotationCenterMarker = false,
                Show3DRotationCenterMarker = true
            };

            // You can easily customize the colors and size of the default HorizontalPositionMarkerVisual3D,
            // by calling CustomizeHorizontalPositionMarkerVisual3D. For example to show white and slightly bigger marker use:
            //_standardMouseCameraController.CustomizeHorizontalPositionMarkerVisual3D(color: Colors.Black, alternativeColor: Colors.LightGray, size: 25);;
            
            RootGrid.Children.Add(_standardMouseCameraController);

                        
            // To fully customize the HorizontalPositionMarkerVisual3D, create your own instance
            // and set it to MouseCameraController.Custom3DRotationCenterMarker property.
            _customHorizontalPositionMarkerVisual3D = new HorizontalPositionMarkerVisual3D()
            {
                Color = Colors.Yellow,                 // Default value is White
                AxisLineColor = Colors.Orange,         // Default value is White
                AlternativeColor = Colors.Orange,      // Default value is DimGray
                Size = 25,                                // This is a size in screen space coordinates. Default value is 25.
                ShowRotationAngle = true,                 // Show rotation amount (camera Heading change). This is not shown for FreeCamera.
                CircleLineThickness = 0.2,                // Note that this value is set a fraction of the circle's radius
                AxisLineThickness = 0.2,                  // Note that this value is set a fraction of the circle's radius
                HiddenLineThickness = 0.7,                // This is used only in Ab3d.DXEngine; this value is in screen space coordinates (as LineThickness)
                AxisLineStartRadius = 1.6,                // Specifies where the axis lines starts (value is in units relative to circle's radius). Default value is 1.4.
                AxisLineEndRadius = 3.0,                  // Specifies where the axis lines ends (value is in units relative to circle's radius). Default value is 2.2.
                WidthDirection = new Vector3D(1, 0, 0),   // Default direction for Y up coordinate system. 
                HeightDirection = new Vector3D(0, 0, -1), // Default direction for Y up coordinate system. This can be changed to (0, 1, 0) for Z up coordinate system.
            };
            

            // To change the setting that are used to create the standard rotation marker,
            // we need to create a new instance of CameraTargetPositionAdorner and change its properties before the marker is shown.
            _adjustedCameraTargetPositionAdorner = new CameraTargetPositionAdorner(ViewportBorder)
            {
                // Default values are commented:
                //Radius = 15,
                //InnerRadius = 11,
                //MainCircleThickness = 2,
                //OuterCircleThickness = 0.4,
                //LinesLength = 10,
                //MainBrush = Brushes.White,
                //InnerBrush = new SolidColorBrush(Color.FromArgb(128, 128, 128, 128)), // 50% transparent gray     

                // Changed properties
                Radius = 10,
                InnerRadius = 8,
                MainCircleThickness = 2,
                OuterCircleThickness = 1,
                LinesLength = 8,
                MainBrush = Brushes.Yellow,
                InnerBrush = new SolidColorBrush(Color.FromArgb(128, 255, 255, 128)) // 50% transparent yellow                
            };

            // To provide custom rendering logic for rotation marker, 
            // we need to create a new class that is derived from CameraTargetPositionAdorner and override the OnRender method
            _customCameraTargetPositionAdorner = new CustomCameraTargetPositionAdorner(ViewportBorder)
            {
                Radius = 18,
                InnerRadius = 16,
                LinesLength = 10,
                OuterCircleThickness = 1.5,
            };


            // Additional customization:
            // It is possible to fully customize how the rotation marker is shown with creating a class that is derived from MouseCameraController
            // and then override the following methods:
            // - ShowRotationMarker3DBasePositionMarkerVisual3D positionMarkerVisual3D, Point3D cameraRotationCenterPosition)
            // - ShowRotationAdorner(Point rotationCenterPosition)
            // - HideRotationAdorner() methods. 
            //
            // See also CustomRotation3DMarker sample in Ab3d.PowerToys samples.
        }

        private void OnRotationMarkerRadioButtonChecked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded)
                return;

            
            // Reset settings
            _standardMouseCameraController.ShowRotationCenterMarker = false;
            _standardMouseCameraController.Show3DRotationCenterMarker = false;
            _standardMouseCameraController.Custom3DRotationCenterMarker = null;
            
            
            if (HorizontalPositionMarkerVisual3DRadioButton.IsChecked ?? false)
            {
                _standardMouseCameraController.Show3DRotationCenterMarker = true;
                
                // Just in case we called Customize3DRotationCenterMarker before, we need to reset the values to the default ones.
                _standardMouseCameraController.Customize3DRotationCenterMarker(color: Colors.White, alternativeColor: Colors.DimGray, size: 25);
            }
            else if (BlackHorizontalPositionMarkerVisual3DRadioButton.IsChecked ?? false)
            {
                _standardMouseCameraController.Show3DRotationCenterMarker = true;
                _standardMouseCameraController.Customize3DRotationCenterMarker(color: Colors.Black, alternativeColor: Colors.LightGray, size: 80);
            }
            else if (CustomHorizontalPositionMarkerVisual3DRadioButton.IsChecked ?? false)
            {
                _standardMouseCameraController.Show3DRotationCenterMarker = true;
                _standardMouseCameraController.Custom3DRotationCenterMarker = _customHorizontalPositionMarkerVisual3D;
            }
            else if (StandardRadioButton.IsChecked ?? false)
            {
                _standardMouseCameraController.ShowRotationCenterMarker = true;
            }            
            else if (ChangedStandardRadioButton.IsChecked ?? false)
            {
                _standardMouseCameraController.ShowRotationCenterMarker = true;
                _standardMouseCameraController.RotationCenterAdorner = _adjustedCameraTargetPositionAdorner;
            }
            else if (CustomRadioButton.IsChecked ?? false)
            {
                _standardMouseCameraController.ShowRotationCenterMarker = true;
                _standardMouseCameraController.RotationCenterAdorner = _customCameraTargetPositionAdorner;
            }
            //else if ((NoneRadioButton.IsChecked ?? false))   
        }

        class CustomCameraTargetPositionAdorner : CameraTargetPositionAdorner
        {
            public CustomCameraTargetPositionAdorner(UIElement adornedElement) 
                : base(adornedElement)
            {
            }

            /// <inheritdoc />
            protected override void OnRender(DrawingContext dc)
            {
                double innerThickness = Math.Abs(Radius - InnerRadius);
                double usedInnerRadius = InnerRadius + (innerThickness / 2);

                var mainPen = new Pen(MainBrush, MainCircleThickness);
                var outerPen = new Pen(MainBrush, OuterCircleThickness);
                var innerPen = new Pen(InnerBrush, innerThickness);

                Point position = Position; // get local accessor for DependencyProperty

                // Draw outer circle
                dc.DrawEllipse(null, mainPen, position, Radius, Radius);

                // Draw inner circle (usually used to show marker on bright background)
                dc.DrawEllipse(null, innerPen, position, usedInnerRadius, usedInnerRadius);


                double crossSize = LinesLength;


                // draw three lines from the center position
                dc.DrawLine(outerPen,
                    new Point(position.X, position.Y),
                    new Point(position.X, position.Y - crossSize));

                double dx = Math.Cos(30 * Math.PI / 180.0) * crossSize;
                double dy = Math.Sin(30 * Math.PI / 180.0) * crossSize;

                dc.DrawLine(outerPen,
                    new Point(position.X, position.Y),
                    new Point(position.X + dx, position.Y + dy));

                dc.DrawLine(outerPen,
                    new Point(position.X, position.Y),
                    new Point(position.X - dx, position.Y + dy));
            }
        }
    }
}
