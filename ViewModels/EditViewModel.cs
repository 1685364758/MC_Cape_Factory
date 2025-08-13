using MCCapeFactory.ViewModels.Commands;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using System;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Windows;

// 操，命名空间冲突了，给WPF的类型起个别名，省得每次都写全名
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MCCapeFactory.ViewModels
{
    public class EditViewModel : ViewModelBase
    {
        // --- Private state for editing logic ---
        private readonly string _originalImagePath;
        private readonly ImageEditState _editState; // The model state we are editing
        private readonly Timer _debounceTimer;

        // --- State for the new, advanced crop interaction ---
        private enum CropInteractionState { None, Drawing, Moving, Resizing }
        private enum ResizeHandle { None, Top, Bottom, Left, Right, TopLeft, TopRight, BottomLeft, BottomRight }
        private CropInteractionState _interactionState = CropInteractionState.None;
        private ResizeHandle _activeResizeHandle = ResizeHandle.None;
        private Point _dragStartPoint; // Mouse position where the drag started
        private Rect _cropRectAtDragStart; // State of the crop rectangle when the drag started
        
        // --- State for fixing the coordinate bug ---
        private Size _previewRenderSize; // The current size of the UI container
        private Rect _imageRenderRect = Rect.Empty; // The ACTUAL rect of the image inside the container, accounting for letterboxing
        private const int HandleSize = 8; // Pixel size for detecting resize handles

        // --- Public Properties for Binding ---
        public BitmapImage PreviewImage { get; private set; }

        public int OpacityPercent { get; set; } = 100;

        private bool _isCroppingEnabled;
        public bool IsCroppingEnabled
        {
            get => _isCroppingEnabled;
            set 
            {
                if (SetProperty(ref _isCroppingEnabled, value))
                {
                    // Bug Fix: User disabled cropping, so clear the selection rectangle.
                    if (!_isCroppingEnabled)
                    {
                        DisplayCropRectangle = Rect.Empty;
                    }
                    // Trigger a cursor update
                    OnPropertyChanged(nameof(IsCroppingEnabled));
                }
            }
        }

        public bool KeepAspectRatio { get; set; }

        private Rect _displayCropRectangle;
        public Rect DisplayCropRectangle
        {
            get => _displayCropRectangle;
            set
            {
                if(SetProperty(ref _displayCropRectangle, value))
                {
                    UpdateCropDimensionsText();
                    // Manually notify the view to re-render the rectangle
                    OnPropertyChanged(nameof(DisplayCropRectangle));
                }
            }
        }
        
        public string CropDimensionsText { get; private set; }

        public ICommand ResetCommand { get; }

        public EditViewModel(string imagePath, ImageEditState editState)
        {
            _originalImagePath = imagePath;
            _editState = editState;
            _debounceTimer = new Timer(_ => { /* Kept for future use */ }, null, Timeout.Infinite, Timeout.Infinite);

            ResetCommand = new RelayCommand(_ => Reset());
            
            LoadStateFromModel();
            LoadOriginalImage();
        }

        private void LoadOriginalImage()
        {
            try
            {
                using var image = Image.Load(_originalImagePath);
                using var ms = new MemoryStream();
                image.Save(ms, new PngEncoder());
                ms.Position = 0;

                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = ms;
                bitmapImage.EndInit();
                bitmapImage.Freeze();

                PreviewImage = bitmapImage;
                OnPropertyChanged(nameof(PreviewImage));
            }
            catch (Exception) { PreviewImage = null; }
        }
        
        private void LoadStateFromModel()
        {
            OpacityPercent = _editState.OpacityPercent;
            IsCroppingEnabled = _editState.IsCroppingEnabled;
            KeepAspectRatio = _editState.KeepAspectRatio;

            OnPropertyChanged(nameof(OpacityPercent));
            OnPropertyChanged(nameof(IsCroppingEnabled));
            OnPropertyChanged(nameof(KeepAspectRatio));
            
            // The display rectangle will be calculated once the view size is known.
        }
        
        /// <summary>
        /// Critical Fix: Called when the view's container size changes. Calculates the actual
        /// rendered position and size of the image, accounting for uniform stretching.
        /// </summary>
        public void ViewSizeChanged(Size newSize)
        {
            _previewRenderSize = newSize;
            if (PreviewImage == null || _previewRenderSize.Width == 0 || _previewRenderSize.Height == 0)
            {
                _imageRenderRect = Rect.Empty;
                return;
            }

            var containerAspect = _previewRenderSize.Width / _previewRenderSize.Height;
            var imageAspect = (double)PreviewImage.PixelWidth / PreviewImage.PixelHeight;

            double renderedWidth, renderedHeight, x, y;

            if (imageAspect > containerAspect) // Image is wider, letterboxed
            {
                renderedWidth = _previewRenderSize.Width;
                renderedHeight = renderedWidth / imageAspect;
                x = 0;
                y = (_previewRenderSize.Height - renderedHeight) / 2;
            }
            else // Image is taller, pillarboxed
            {
                renderedHeight = _previewRenderSize.Height;
                renderedWidth = renderedHeight * imageAspect;
                y = 0;
                x = (_previewRenderSize.Width - renderedWidth) / 2;
            }
            _imageRenderRect = new Rect(x, y, renderedWidth, renderedHeight);
            
            // Now that we have the correct image render area, we can update the display crop rectangle
            UpdateDisplayCropRectangleFromModel();
        }

        /// <summary>
        /// Converts the relative rectangle stored in the model to an absolute
        /// pixel rectangle for display on the canvas.
        /// </summary>
        private void UpdateDisplayCropRectangleFromModel()
        {
            if (_imageRenderRect.IsEmpty || _editState.RelativeCropRectangle.IsEmpty)
            {
                DisplayCropRectangle = Rect.Empty;
                return;
            }

            DisplayCropRectangle = new Rect(
                _imageRenderRect.X + _editState.RelativeCropRectangle.X * _imageRenderRect.Width,
                _imageRenderRect.Y + _editState.RelativeCropRectangle.Y * _imageRenderRect.Height,
                _editState.RelativeCropRectangle.Width * _imageRenderRect.Width,
                _editState.RelativeCropRectangle.Height * _imageRenderRect.Height
            );
        }

        #region New Crop Interaction Logic

        public void MouseDown(Point p)
        {
            _dragStartPoint = p;
            _cropRectAtDragStart = DisplayCropRectangle;
            _activeResizeHandle = GetHandleAtPoint(p);

            if (_activeResizeHandle != ResizeHandle.None)
            {
                _interactionState = CropInteractionState.Resizing;
            }
            else if (DisplayCropRectangle.Contains(p))
            {
                _interactionState = CropInteractionState.Moving;
            }
            else
            {
                _interactionState = CropInteractionState.Drawing;
                // Start drawing from the mouse down point
                DisplayCropRectangle = new Rect(p, p);
            }
        }
        
        public void MouseMove(Point p)
        {
            switch (_interactionState)
            {
                case CropInteractionState.Drawing:
                    UpdateDrawing(p);
                    break;
                case CropInteractionState.Moving:
                    UpdateMoving(p);
                    break;
                case CropInteractionState.Resizing:
                    UpdateResizing(p);
                    break;
            }
        }
        
        public void MouseUp(Point p)
        {
            if (_interactionState != CropInteractionState.None)
            {
                // Clamp the final rect to be within the image bounds
                var finalRect = DisplayCropRectangle;
                finalRect.Intersect(_imageRenderRect);

                if (finalRect.Width < 1 || finalRect.Height < 1)
                {
                    finalRect = Rect.Empty;
                }
                DisplayCropRectangle = finalRect;
            }

            _interactionState = CropInteractionState.None;
            _activeResizeHandle = ResizeHandle.None;
        }

        private void UpdateDrawing(Point p)
        {
            // Bug Fix: Anchor the drawing rect at the start point.
            double width = Math.Abs(p.X - _dragStartPoint.X);
            double height = Math.Abs(p.Y - _dragStartPoint.Y);

            if (KeepAspectRatio)
            {
                const double aspectRatio = 5.0 / 8.0;
                if (width / aspectRatio > height)
                    height = width / aspectRatio;
                else
                    width = height * aspectRatio;
            }
            
            double x = p.X >= _dragStartPoint.X ? _dragStartPoint.X : _dragStartPoint.X - width;
            double y = p.Y >= _dragStartPoint.Y ? _dragStartPoint.Y : _dragStartPoint.Y - height;

            DisplayCropRectangle = new Rect(x, y, width, height);
        }

        private void UpdateMoving(Point p)
        {
            var delta = p - _dragStartPoint;
            var newRect = _cropRectAtDragStart;
            newRect.Offset(delta);
            DisplayCropRectangle = newRect;
        }

        private void UpdateResizing(Point p)
        {
            var newRect = _cropRectAtDragStart;

            // Get the anchor point (opposite the handle) for constrained resize
            Point anchor = GetResizeAnchor(newRect, _activeResizeHandle);
            
            // Calculate new width/height based on mouse movement from anchor
            double width = Math.Abs(p.X - anchor.X);
            double height = Math.Abs(p.Y - anchor.Y);

            if (KeepAspectRatio)
            {
                const double aspectRatio = 5.0 / 8.0;
                // Determine dominant axis based on handle type
                bool isHorizontal = _activeResizeHandle.ToString().Contains("Left") || _activeResizeHandle.ToString().Contains("Right");
                bool isVertical = _activeResizeHandle.ToString().Contains("Top") || _activeResizeHandle.ToString().Contains("Bottom");

                if (isHorizontal && !isVertical) // Side handles
                    height = width / aspectRatio;
                else if (isVertical && !isHorizontal) // Top/Bottom handles
                    width = height * aspectRatio;
                else // Corner handles
                {
                    if (width / aspectRatio > height)
                        height = width / aspectRatio;
                    else
                        width = height * aspectRatio;
                }
            }

            // Calculate new top-left from anchor and new size
            double x = p.X >= anchor.X ? anchor.X : anchor.X - width;
            double y = p.Y >= anchor.Y ? anchor.Y : anchor.Y - height;

            DisplayCropRectangle = new Rect(x, y, width, height);
        }

        public Cursor GetCursor(Point p)
        {
            if (!_isCroppingEnabled) return Cursors.Arrow;

            var handle = GetHandleAtPoint(p);
            switch (handle)
            {
                case ResizeHandle.TopLeft: case ResizeHandle.BottomRight: return Cursors.SizeNWSE;
                case ResizeHandle.TopRight: case ResizeHandle.BottomLeft: return Cursors.SizeNESW;
                case ResizeHandle.Top: case ResizeHandle.Bottom: return Cursors.SizeNS;
                case ResizeHandle.Left: case ResizeHandle.Right: return Cursors.SizeWE;
                default:
                    return DisplayCropRectangle.Contains(p) ? Cursors.SizeAll : Cursors.Cross;
            }
        }

        private ResizeHandle GetHandleAtPoint(Point p)
        {
            if (DisplayCropRectangle.IsEmpty) return ResizeHandle.None;
            var r = DisplayCropRectangle;
            var halfHandle = HandleSize / 2.0;

            if (new Rect(r.Left - halfHandle, r.Top - halfHandle, HandleSize, HandleSize).Contains(p)) return ResizeHandle.TopLeft;
            if (new Rect(r.Right - halfHandle, r.Top - halfHandle, HandleSize, HandleSize).Contains(p)) return ResizeHandle.TopRight;
            if (new Rect(r.Left - halfHandle, r.Bottom - halfHandle, HandleSize, HandleSize).Contains(p)) return ResizeHandle.BottomLeft;
            if (new Rect(r.Right - halfHandle, r.Bottom - halfHandle, HandleSize, HandleSize).Contains(p)) return ResizeHandle.BottomRight;
            
            if (Math.Abs(p.Y - r.Top) < halfHandle && p.X > r.Left && p.X < r.Right) return ResizeHandle.Top;
            if (Math.Abs(p.Y - r.Bottom) < halfHandle && p.X > r.Left && p.X < r.Right) return ResizeHandle.Bottom;
            if (Math.Abs(p.X - r.Left) < halfHandle && p.Y > r.Top && p.Y < r.Bottom) return ResizeHandle.Left;
            if (Math.Abs(p.X - r.Right) < halfHandle && p.Y > r.Top && p.Y < r.Bottom) return ResizeHandle.Right;
            
            return ResizeHandle.None;
        }

        private Point GetResizeAnchor(Rect rect, ResizeHandle handle)
        {
            switch(handle)
            {
                case ResizeHandle.TopLeft: return rect.BottomRight;
                case ResizeHandle.Top: return new Point(rect.Left + rect.Width / 2, rect.Bottom);
                case ResizeHandle.TopRight: return rect.BottomLeft;
                case ResizeHandle.Left: return new Point(rect.Right, rect.Top + rect.Height / 2);
                case ResizeHandle.Right: return new Point(rect.Left, rect.Top + rect.Height / 2);
                case ResizeHandle.BottomLeft: return rect.TopRight;
                case ResizeHandle.Bottom: return new Point(rect.Left + rect.Width / 2, rect.Top);
                case ResizeHandle.BottomRight: return rect.TopLeft;
                default: return new Point();
            }
        }
        #endregion

        private void UpdateCropDimensionsText()
        {
            if (DisplayCropRectangle.IsEmpty || PreviewImage == null || _imageRenderRect.IsEmpty || _imageRenderRect.Width == 0)
            {
                CropDimensionsText = string.Empty;
                OnPropertyChanged(nameof(CropDimensionsText));
                return;
            }

            // To calculate actual pixels, we need the scale of the rendered image vs its original pixel dimensions
            double scaleX = _imageRenderRect.Width / PreviewImage.PixelWidth;
            double scaleY = _imageRenderRect.Height / PreviewImage.PixelHeight;

            // Find intersection to get the part of the crop rect that is actually over the image
            var intersectRect = Rect.Intersect(DisplayCropRectangle, _imageRenderRect);

            int actualWidth = (int)Math.Round(intersectRect.Width / scaleX);
            int actualHeight = (int)Math.Round(intersectRect.Height / scaleY);

            CropDimensionsText = $"{actualWidth} x {actualHeight} 像素";
            OnPropertyChanged(nameof(CropDimensionsText));
        }

        private void Reset()
        {
            _editState.Reset();
            LoadStateFromModel();
            // This will also trigger the display rect to update to empty
        }

        /// <summary>
        /// Critical Fix: Saves the final state back to the model object.
        /// Converts the absolute display rectangle back to a relative rectangle based on the
        /// actual image render area, not the container. This fixes the main bug.
        /// </summary>
        public void SaveChanges()
        {
            _editState.OpacityPercent = this.OpacityPercent;
            _editState.IsCroppingEnabled = this.IsCroppingEnabled;
            _editState.KeepAspectRatio = this.KeepAspectRatio;
            
            if (IsCroppingEnabled && !DisplayCropRectangle.IsEmpty && _imageRenderRect.Width > 0 && _imageRenderRect.Height > 0)
            {
                var intersectRect = Rect.Intersect(DisplayCropRectangle, _imageRenderRect);
                if (intersectRect.IsEmpty)
                {
                     _editState.RelativeCropRectangle = Rect.Empty;
                }
                else
                {
                    // Convert the absolute screen crop rect to be relative to the image render rect
                    _editState.RelativeCropRectangle = new Rect(
                        (intersectRect.X - _imageRenderRect.X) / _imageRenderRect.Width,
                        (intersectRect.Y - _imageRenderRect.Y) / _imageRenderRect.Height,
                        intersectRect.Width / _imageRenderRect.Width,
                        intersectRect.Height / _imageRenderRect.Height
                    );
                }
            }
            else
            {
                _editState.RelativeCropRectangle = Rect.Empty;
            }
        }
    }
}
