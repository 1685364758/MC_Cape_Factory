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

        private int _opacityPercent = 100;
        public int OpacityPercent
        {
            get => _opacityPercent;
            set => SetProperty(ref _opacityPercent, value);
        }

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

        private bool _keepAspectRatio;
        public bool KeepAspectRatio
        {
            get => _keepAspectRatio;
            set => SetProperty(ref _keepAspectRatio, value);
        }

        // 新加一个属性，绑定到复选框，控制裁剪是不是要被限制在图片内部
        private bool _clampToImageBounds;
        public bool ClampToImageBounds
        {
            get => _clampToImageBounds;
            set => SetProperty(ref _clampToImageBounds, value);
        }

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
            // SetProperty in each setter will handle the change notification.
            // No need for explicit OnPropertyChanged calls here anymore.
            OpacityPercent = _editState.OpacityPercent;
            IsCroppingEnabled = _editState.IsCroppingEnabled;
            KeepAspectRatio = _editState.KeepAspectRatio;
            ClampToImageBounds = _editState.ClampToImageBounds; // 从状态对象里加载
            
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
                // 核心修复：再也不用Intersect来粗暴地裁剪选框了。
                // 交互结束了，当前的选框就是最终结果。
                // 实时更新的方法已经处理了所有限制逻辑。
                var finalRect = DisplayCropRectangle;

                // 做个健全性检查，如果用户只是点了下没拖动，或者框太小，就清掉。
                if (finalRect.Width < 2 || finalRect.Height < 2)
                {
                    DisplayCropRectangle = Rect.Empty;
                }
            }

            _interactionState = CropInteractionState.None;
            _activeResizeHandle = ResizeHandle.None;
        }

        private void UpdateDrawing(Point p)
        {
            var anchor = _dragStartPoint;
            var currentPoint = p;
            
            // 如果不保持比例，但需要限制边界，我们就直接把鼠标坐标限制在图里。
            if (ClampToImageBounds && !KeepAspectRatio && !_imageRenderRect.IsEmpty)
            {
                currentPoint.X = Math.Max(_imageRenderRect.Left, Math.Min(_imageRenderRect.Right, currentPoint.X));
                currentPoint.Y = Math.Max(_imageRenderRect.Top, Math.Min(_imageRenderRect.Bottom, currentPoint.Y));
            }

            var width = Math.Abs(currentPoint.X - anchor.X);
            var height = Math.Abs(currentPoint.Y - anchor.Y);

            if (KeepAspectRatio)
            {
                const double aspectRatio = 5.0 / 8.0;

                // 先根据用户手势调整一个维度以匹配长宽比
                if (width / aspectRatio > height)
                    height = width / aspectRatio;
                else
                    width = height * aspectRatio;

                // 如果需要限制，就检查调整后的矩形是否超界，如果超了就等比例缩放回来。
                if (ClampToImageBounds && !_imageRenderRect.IsEmpty)
                {
                    double maxWidth = (p.X >= anchor.X) ? _imageRenderRect.Right - anchor.X : anchor.X - _imageRenderRect.Left;
                    double maxHeight = (p.Y >= anchor.Y) ? _imageRenderRect.Bottom - anchor.Y : anchor.Y - _imageRenderRect.Top;

                    // 确保不为负
                    maxWidth = Math.Max(0, maxWidth);
                    maxHeight = Math.Max(0, maxHeight);

                    if (width > maxWidth) {
                        height *= maxWidth / width;
                        width = maxWidth;
                    }
                    if (height > maxHeight) {
                        width *= maxHeight / height;
                        height = maxHeight;
                    }
                }
            }
            
            // 根据原始鼠标方向和最终计算出的宽高来定左上角
            var x = p.X >= anchor.X ? anchor.X : anchor.X - width;
            var y = p.Y >= anchor.Y ? anchor.Y : anchor.Y - height;

            DisplayCropRectangle = new Rect(x, y, width, height);
        }

        private void UpdateMoving(Point p)
        {
            var delta = p - _dragStartPoint;
            var newRect = _cropRectAtDragStart;
            newRect.Offset(delta);

            // 如果勾选了限制，就用一种不会让矩形变形的方式把它拉回边界内
            if (ClampToImageBounds && !_imageRenderRect.IsEmpty)
            {
                double offsetX = 0;
                if (newRect.Left < _imageRenderRect.Left)
                    offsetX = _imageRenderRect.Left - newRect.Left;
                else if (newRect.Right > _imageRenderRect.Right)
                    offsetX = _imageRenderRect.Right - newRect.Right;
                
                double offsetY = 0;
                if (newRect.Top < _imageRenderRect.Top)
                    offsetY = _imageRenderRect.Top - newRect.Top;
                else if (newRect.Bottom > _imageRenderRect.Bottom)
                    offsetY = _imageRenderRect.Bottom - newRect.Bottom;

                newRect.Offset(offsetX, offsetY);
            }

            DisplayCropRectangle = newRect;
        }

        private void UpdateResizing(Point p)
        {
            var anchor = GetResizeAnchor(_cropRectAtDragStart, _activeResizeHandle);
            var currentPoint = p;

            bool isHorizontal = _activeResizeHandle.ToString().Contains("Left") || _activeResizeHandle.ToString().Contains("Right");
            bool isVertical = _activeResizeHandle.ToString().Contains("Top") || _activeResizeHandle.ToString().Contains("Bottom");

            // Step 1: Calculate raw width and height based on interaction type
            double width, height;
            const double aspectRatio = 5.0 / 8.0;

            if (isVertical && !isHorizontal) // Pure vertical drag
            {
                height = Math.Abs(currentPoint.Y - anchor.Y);
                width = KeepAspectRatio ? height * aspectRatio : _cropRectAtDragStart.Width;
            }
            else if (isHorizontal && !isVertical) // Pure horizontal drag
            {
                width = Math.Abs(currentPoint.X - anchor.X);
                height = KeepAspectRatio ? width / aspectRatio : _cropRectAtDragStart.Height;
            }
            else // Corner drag
            {
                width = Math.Abs(currentPoint.X - anchor.X);
                height = Math.Abs(currentPoint.Y - anchor.Y);
                if (KeepAspectRatio)
                {
                    if (width / aspectRatio > height)
                        height = width / aspectRatio;
                    else
                        width = height * aspectRatio;
                }
            }

            // Step 2: Clamp width and height to image bounds if required
            if (ClampToImageBounds && !_imageRenderRect.IsEmpty)
            {
                double maxWidth, maxHeight;
                
                // Core Fix: Calculate max dimensions correctly based on handle type, not mouse position on the other axis.
                if (isVertical && !isHorizontal)
                {
                    maxHeight = p.Y >= anchor.Y ? _imageRenderRect.Bottom - anchor.Y : anchor.Y - _imageRenderRect.Top;
                    maxWidth = _imageRenderRect.Width;
                }
                else if (isHorizontal && !isVertical)
                {
                    maxWidth = p.X >= anchor.X ? _imageRenderRect.Right - anchor.X : anchor.X - _imageRenderRect.Left;
                    maxHeight = _imageRenderRect.Height;
                }
                else // Corner drag
                {
                    maxWidth = p.X >= anchor.X ? _imageRenderRect.Right - anchor.X : anchor.X - _imageRenderRect.Left;
                    maxHeight = p.Y >= anchor.Y ? _imageRenderRect.Bottom - anchor.Y : anchor.Y - _imageRenderRect.Top;
                }

                maxWidth = Math.Max(0, maxWidth);
                maxHeight = Math.Max(0, maxHeight);

                // Reduce size if it exceeds the max, maintaining aspect ratio if needed
                if (width > maxWidth) {
                    if (KeepAspectRatio) height *= maxWidth / width;
                    width = maxWidth;
                }
                if (height > maxHeight) {
                    if (KeepAspectRatio) width *= maxHeight / height;
                    height = maxHeight;
                }
            }

            // Step 3: Calculate the final top-left position (x, y) based on anchor
            var x = p.X >= anchor.X ? anchor.X : anchor.X - width;
            var y = p.Y >= anchor.Y ? anchor.Y : anchor.Y - height;
            
            // Step 4: For side-drags, re-center the rectangle on the non-dragged axis
            if (isHorizontal && !isVertical) // Horizontal drag, center vertically
            {
                y = anchor.Y - height / 2;
            }
            else if (isVertical && !isHorizontal) // Vertical drag, center horizontally
            {
                x = anchor.X - width / 2;
            }
            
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
            
            // 为了让边框更容易被选中，把检测区域从一条线变成一个矩形条
            if (new Rect(r.Left + halfHandle, r.Top - halfHandle, r.Width - HandleSize, HandleSize).Contains(p)) return ResizeHandle.Top;
            if (new Rect(r.Left + halfHandle, r.Bottom - halfHandle, r.Width - HandleSize, HandleSize).Contains(p)) return ResizeHandle.Bottom;
            if (new Rect(r.Left - halfHandle, r.Top + halfHandle, HandleSize, r.Height - HandleSize).Contains(p)) return ResizeHandle.Left;
            if (new Rect(r.Right - halfHandle, r.Top + halfHandle, HandleSize, r.Height - HandleSize).Contains(p)) return ResizeHandle.Right;
            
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
            
            // 如果完全没交集，那尺寸就是0
            if (intersectRect.IsEmpty)
            {
                CropDimensionsText = "0 x 0 像素";
            }
            else
            {
                int actualWidth = (int)Math.Round(intersectRect.Width / scaleX);
                int actualHeight = (int)Math.Round(intersectRect.Height / scaleY);
                CropDimensionsText = $"{actualWidth} x {actualHeight} 像素";
            }
            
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
            _editState.ClampToImageBounds = this.ClampToImageBounds; // 保存回状态对象
            
            if (IsCroppingEnabled && !DisplayCropRectangle.IsEmpty && _imageRenderRect.Width > 0 && _imageRenderRect.Height > 0)
            {
                // 把绝对像素坐标的选框，转换成相对于图片渲染区域的相对坐标。
                // 这样存，选框就可以在图片外面。
                _editState.RelativeCropRectangle = new Rect(
                    (DisplayCropRectangle.X - _imageRenderRect.X) / _imageRenderRect.Width,
                    (DisplayCropRectangle.Y - _imageRenderRect.Y) / _imageRenderRect.Height,
                    DisplayCropRectangle.Width / _imageRenderRect.Width,
                    DisplayCropRectangle.Height / _imageRenderRect.Height
                );
            }
            else
            {
                _editState.RelativeCropRectangle = Rect.Empty;
            }
        }
    }
}