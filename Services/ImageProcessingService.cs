using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.IO;

namespace MCCloakFactory.Services
{
    public class ImageProcessingService
    {
        // 定义一个类来封装每个部分的数据，可以是图片路径也可以是颜色
        public class CloakPartInput
        {
            public string? ImagePath { get; set; }
            public string? ColorHex { get; set; }
        }

        // 这次，我们用你提供的那个神圣的SVG布局
        public Image? GenerateCloak(Dictionary<string, CloakPartInput> cloakPartInputs, int finalWidth)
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
                if (cloakPartInputs.TryGetValue(name, out var input) && input != null)
                {
                    // 计算这个部分在最终画布上的目标矩形
                    var targetRect = new Rectangle(
                        (int)Math.Round(baseRect.X * scaleX),
                        (int)Math.Round(baseRect.Y * scaleY),
                        (int)Math.Round(baseRect.Width * scaleX),
                        (int)Math.Round(baseRect.Height * scaleY)
                    );

                    // 如果目标尺寸是0，那还处理个鸡巴，跳过
                    if (targetRect.Width == 0 || targetRect.Height == 0) continue;

                    // 优先用图片
                    if (!string.IsNullOrEmpty(input.ImagePath) && File.Exists(input.ImagePath))
                    {
                        using var partImage = Image.Load(input.ImagePath);

                        // 缩放用户提供的图片到目标尺寸，用最近邻插值，保持像素感
                        partImage.Mutate(x => x.Resize(targetRect.Width, targetRect.Height, KnownResamplers.NearestNeighbor));
                        
                        // 把处理好的部分画到最终的画布上
                        finalImage.Mutate(ctx => ctx.DrawImage(partImage, targetRect.Location, 1f));
                        imageDrawn = true;
                    }
                    // 没图片就用颜色
                    else if (!string.IsNullOrEmpty(input.ColorHex) && Rgba32.TryParseHex(input.ColorHex, out var color))
                    {
                        // 用一个临时图像来创建纯色填充，然后画到主画布上
                        // 这样就不需要 SixLabors.ImageSharp.Drawing 这个包了，操
                        using (var colorFill = new Image<Rgba32>(targetRect.Width, targetRect.Height))
                        {
                            // 给临时图像上色
                            colorFill.Mutate(c => c.BackgroundColor(color));
                            // 把上了色的临时图像画到最终画布的指定位置
                            finalImage.Mutate(ctx => ctx.DrawImage(colorFill, targetRect.Location, 1f));
                        }
                        imageDrawn = true;
                    }
                }
            }

            return imageDrawn ? finalImage.Clone() : null;
        }
    }
}