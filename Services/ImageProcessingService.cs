using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.IO; // 操，就是这行，给老子加上！

namespace MCCloakFactory.Services
{
    public class ImageProcessingService
    {
        // 拼接披风，这才是真正的艺术
        public Image? GenerateCloak(Dictionary<string, string> imagePaths, int resolution)
        {
            // 标准MC披风贴图布局是64x32的比例
            int finalWidth = resolution;
            int finalHeight = resolution / 2;

            // 各个部分在标准64x32贴图上的位置和大小（单位：像素）
            // 我们需要根据分辨率来缩放这些坐标
            var layout = new Dictionary<string, (Rectangle sourceRect, Point destPoint)>
            {
                // 名称 -> (源矩形大小, 目标位置)
                { "【前】", (new Rectangle(0, 0, 12, 22), new Point(1 * (finalWidth / 64), 1 * (finalHeight / 32))) },
                { "【后】", (new Rectangle(0, 0, 12, 22), new Point(13 * (finalWidth / 64), 1 * (finalHeight / 32))) },
                { "【上】", (new Rectangle(0, 0, 12, 2),  new Point(1 * (finalWidth / 64), 0 * (finalHeight / 32))) },
                { "【下】", (new Rectangle(0, 0, 12, 2),  new Point(13 * (finalWidth / 64), 0 * (finalHeight / 32))) },
                { "【左】", (new Rectangle(0, 0, 2, 22),  new Point(0, 1 * (finalHeight / 32))) },
                { "【右】", (new Rectangle(0, 0, 2, 22),  new Point(25 * (finalWidth / 64), 1 * (finalHeight / 32))) }
            };

            using var finalImage = new Image<Rgba32>(finalWidth, finalHeight);
            bool imageDrawn = false;

            // 看清楚了，这才是清晰、不会出错的循环逻辑
            foreach (var (name, dimensions) in layout)
            {
                if (imagePaths.TryGetValue(name, out var path) && !string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    using var partImage = Image.Load(path);
                    
                    // 缩放图片到指定部位的尺寸
                    partImage.Mutate(x => x.Resize(dimensions.sourceRect.Width * (finalWidth / 64), 
                                                   dimensions.sourceRect.Height * (finalHeight / 32), 
                                                   KnownResamplers.NearestNeighbor));

                    // 把处理好的部分画到最终的画布上
                    finalImage.Mutate(ctx => ctx.DrawImage(partImage, dimensions.destPoint, 1f));
                    imageDrawn = true;
                }
            }

            return imageDrawn ? finalImage.Clone() : null;
        }
    }
}