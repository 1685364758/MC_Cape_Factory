using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.IO;

namespace MCCloakFactory.Services
{
    public class ImageProcessingService
    {
        // 这次，我们用你提供的那个神圣的SVG布局
        public Image? GenerateCloak(Dictionary<string, string> imagePaths, int finalWidth)
        {
            // 保证2:1的比例，操，这是关键
            int finalHeight = finalWidth / 2;

            // 这是MC标准64x32披风贴图上每个部分的精确坐标和尺寸
            // 我们会根据这个基准来缩放所有东西
            var layout = new Dictionary<string, Rectangle>
            {
                { "【上】", new Rectangle(1, 0, 10, 1) },
                { "【下】", new Rectangle(11, 0, 10, 1) },
                { "【左】", new Rectangle(0, 1, 1, 16) },
                { "【前】", new Rectangle(1, 1, 10, 16) },
                { "【右】", new Rectangle(11, 1, 1, 16) },
                { "【后】", new Rectangle(12, 1, 10, 16) }
            };

            using var finalImage = new Image<Rgba32>(finalWidth, finalHeight);
            bool imageDrawn = false;

            // 计算缩放比例
            double scaleX = finalWidth / 64.0;
            double scaleY = finalHeight / 32.0;

            foreach (var (name, baseRect) in layout)
            {
                if (imagePaths.TryGetValue(name, out var path) && !string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    using var partImage = Image.Load(path);
                    
                    // 计算这个部分在最终画布上的目标尺寸
                    var targetWidth = (int)Math.Round(baseRect.Width * scaleX);
                    var targetHeight = (int)Math.Round(baseRect.Height * scaleY);

                    // 如果目标尺寸是0，那还处理个鸡巴，跳过
                    if (targetWidth == 0 || targetHeight == 0) continue;

                    // 缩放用户提供的图片到目标尺寸，用最近邻插值，保持像素感
                    partImage.Mutate(x => x.Resize(targetWidth, targetHeight, KnownResamplers.NearestNeighbor));

                    // 计算这个部分在最终画布上的目标位置
                    var targetX = (int)Math.Round(baseRect.X * scaleX);
                    var targetY = (int)Math.Round(baseRect.Y * scaleY);

                    // 把处理好的部分画到最终的画布上
                    finalImage.Mutate(ctx => ctx.DrawImage(partImage, new Point(targetX, targetY), 1f));
                    imageDrawn = true;
                }
            }

            return imageDrawn ? finalImage.Clone() : null;
        }
    }
}