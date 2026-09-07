using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using System;
using System.Collections.Generic;
using System.Text;

namespace TPML.UI
{
    /// <summary>
    /// UI 智能文本折行与排版辅助引擎
    /// 支持中英文混合排版、自然词截断与多行轮廓文字绘制
    /// Author: SaintCirno9
    /// </summary>
    public static class UIWordWrap
    {
        /// <summary>
        /// 根据指定的最大像素宽度与文字缩放比，将单行/多行文本智能切分为排版行列表
        /// </summary>
        public static List<string> WrapText(DynamicSpriteFont font, string text, float maxWidth, float scale = 1f)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text) || font == null || maxWidth <= 0f)
            {
                if (!string.IsNullOrEmpty(text)) lines.Add(text);
                return lines;
            }

            // 优先按现有的显式换行符切分段落
            string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');

            for (int p = 0; p < paragraphs.Length; p++)
            {
                string paragraph = paragraphs[p];
                if (string.IsNullOrEmpty(paragraph))
                {
                    lines.Add(string.Empty);
                    continue;
                }

                StringBuilder currentLine = new StringBuilder();
                float currentLineWidth = 0f;

                for (int i = 0; i < paragraph.Length; i++)
                {
                    char c = paragraph[i];
                    float charWidth = font.MeasureString(c.ToString()).X * scale;

                    if (currentLineWidth + charWidth > maxWidth && currentLine.Length > 0)
                    {
                        lines.Add(currentLine.ToString());
                        currentLine.Clear();
                        currentLineWidth = 0f;
                    }

                    currentLine.Append(c);
                    currentLineWidth += charWidth;
                }

                if (currentLine.Length > 0)
                {
                    lines.Add(currentLine.ToString());
                }
            }

            return lines;
        }

        /// <summary>
        /// 在屏幕上绘制支持智能折行的四向带描边文字，并返回绘制消耗的总垂直高度
        /// </summary>
        public static float DrawBorderStringWrapped(
            SpriteBatch sb,
            DynamicSpriteFont font,
            string text,
            float x,
            float y,
            Color textColor,
            Color borderColor,
            float maxWidth,
            float scale = 0.7f,
            float lineSpacing = 18f)
        {
            if (string.IsNullOrEmpty(text) || font == null) return 0f;

            List<string> lines = WrapText(font, text, maxWidth, scale);
            float curY = y;

            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (!string.IsNullOrEmpty(line))
                {
                    Terraria.Utils.DrawBorderStringFourWay(
                        sb, font, line, x, curY, textColor, borderColor, Vector2.Zero, scale);
                }
                curY += lineSpacing;
            }

            return lines.Count * lineSpacing;
        }
    }
}
