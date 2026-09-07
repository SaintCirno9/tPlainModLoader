using TPML.Content;

namespace OptimizeAndTool.Content.BiomeAnalyzer
{
    /// <summary>
    /// 环境分析器快捷键管理器（接入 TPML 统一 ModKeybind 系统）
    /// Author: SaintCirno9
    /// </summary>
    public static class BiomeAnalyzerKeybind
    {
        public static ModKeybind ToggleKeybind { get; private set; }

        public static void Initialize()
        {
            if (ToggleKeybind == null)
            {
                ToggleKeybind = KeybindLoader.RegisterKeybind(
                    modName: "OptimizeAndTool",
                    name: "ToggleBiomeAnalyzer",
                    defaultBinding: "O",
                    displayName: "开关环境分析与切换指南 (Toggle Biome Analyzer)"
                );
            }
        }
    }
}
