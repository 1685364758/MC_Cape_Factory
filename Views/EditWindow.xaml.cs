using MCCapeFactory.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;

namespace MCCapeFactory.Views
{
    public partial class EditWindow : Window
    {
        private EditViewModel _viewModel;

        public EditWindow()
        {
            InitializeComponent();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.SaveChanges();
                this.DialogResult = true;
            }
            else
            {
                this.DialogResult = false;
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _viewModel = this.DataContext as EditViewModel;
            if (_viewModel != null)
            {
                // The ViewModel needs the initial size to calculate rendering rects
                _viewModel.ViewSizeChanged(PreviewContainer.RenderSize);

                // Listen to VM property changes to update UI
                _viewModel.PropertyChanged += (s, args) =>
                {
                    if (args.PropertyName == nameof(EditViewModel.DisplayCropRectangle))
                    {
                        UpdateCropRectangleVisual();
                    }
                };
                // Initialize the crop rectangle visual from the viewmodel's state
                UpdateCropRectangleVisual();
            }
        }

        private void PreviewContainer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // If window size changes, we must inform the ViewModel
            _viewModel?.ViewSizeChanged(e.NewSize);
        }

        private void PreviewContainer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel?.IsCroppingEnabled == true)
            {
                // Capture the mouse to ensure we get events even if the cursor leaves the area
                PreviewContainer.CaptureMouse();
                _viewModel.MouseDown(e.GetPosition(PreviewContainer));
            }
        }

        private void PreviewContainer_MouseMove(object sender, MouseEventArgs e)
        {
            if (_viewModel == null) return;
            var currentPos = e.GetPosition(PreviewContainer);

            // If left button is pressed, we are performing an action (draw, move, resize)
            if (e.LeftButton == MouseButtonState.Pressed && PreviewContainer.IsMouseCaptured)
            {
                _viewModel.MouseMove(currentPos);
            }
            else // Otherwise, we are just hovering, so update the cursor
            {
                // The cursor is now controlled by the ViewModel's logic
                this.Cursor = _viewModel.GetCursor(currentPos);
            }
        }

        private void PreviewContainer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (PreviewContainer.IsMouseCaptured)
            {
                _viewModel?.MouseUp(e.GetPosition(PreviewContainer));
                // Release the mouse and restore default cursor behavior
                PreviewContainer.ReleaseMouseCapture();
                this.Cursor = _viewModel.GetCursor(e.GetPosition(PreviewContainer));
            }
        }
        
        // This method is dedicated to drawing the crop rectangle based on the ViewModel's data
        private void UpdateCropRectangleVisual()
        {
            if (_viewModel == null) return;
            
            var rect = _viewModel.DisplayCropRectangle;
            // The IsCroppingEnabled check is now handled within the ViewModel logic
            if (rect.IsEmpty)
            {
                // Hide instead of collapse to avoid layout shifts
                CropRectangle.Visibility = Visibility.Hidden;
            }
            else
            {
                CropRectangle.Visibility = Visibility.Visible;
                Canvas.SetLeft(CropRectangle, rect.Left);
                Canvas.SetTop(CropRectangle, rect.Top);
                CropRectangle.Width = rect.Width;
                CropRectangle.Height = rect.Height;
            }
        }
    }
}
