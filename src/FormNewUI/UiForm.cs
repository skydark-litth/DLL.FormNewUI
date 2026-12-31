using System;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// 一键装配选项（按需设置；默认值与 FixVideoTimeLine v3.6 现行外观一致）。
    /// 各开关含义见字段注释；不需要一键装配时也可按顺序分别调用 UiTheme / UiDpi 的各个步骤。
    /// </summary>
    public sealed class UiFormOptions
    {
        /// <summary>分组框改为无标题圆角卡片（UiTheme.SkinAllGroupsAsCards）。</summary>
        public bool CardGroups = true;
        /// <summary>普通 Panel / TabPage 的默认浅灰底色并入窗体白（UiTheme.NormalizePanelBacks）。</summary>
        public bool NormalizePanels = true;
        /// <summary>卡片内子控件整体上移的逻辑像素（无标题卡片风格用 12；0 表示不压缩）。</summary>
        public int CompactGroupsBy = 0;
        /// <summary>按当前 DPI 等比缩放，并在超出屏幕工作区时整体 FitScale（UiDpi.Apply）。</summary>
        public bool FitToScreen = true;
        /// <summary>窗体底色 + DWM 圆角 / Mica（UiTheme.Apply）。</summary>
        public bool Mica = true;
        /// <summary>标准控件套皮肤：按钮 / 复选 / 单选 / 文本框（UiTheme.SkinRecursive）。</summary>
        public bool SkinControls = true;
        /// <summary>主操作按钮（强调色填充 + 白字）。</summary>
        public Control[] PrimaryButtons;
        /// <summary>需要套现代表格皮肤的 DataGridView。</summary>
        public DataGridView[] Grids;
        /// <summary>全部套用完成后的收尾回调（宿主可在此做自己的列宽、表头、按钮重排等）。</summary>
        public Action AfterSkinned;
    }

    /// <summary>
    /// 窗体一键装配：把「卡片分组 → (可选)紧凑卡片 → DPI 缩放 → 窗体外观/Mica → 主按钮 → 面板底色 → 表格皮肤 → 控件皮肤 → 收尾回调」
    /// 的固定顺序封装为一次调用。也可按需拆开分别调用 UiTheme / UiDpi 的各个步骤（顺序须与上一致）。
    /// </summary>
    public static class UiForm
    {
        /// <summary>给窗体一键套用 FormNewUI 外观。options 传 null 使用默认选项。</summary>
        public static void Prepare(Form form, UiFormOptions options)
        {
            if (form == null) return;
            if (options == null) options = new UiFormOptions();
            if (options.CardGroups) UiTheme.SkinAllGroupsAsCards(form);
            if (options.CompactGroupsBy > 0) UiTheme.CompactAllGroups(form, options.CompactGroupsBy);
            if (options.FitToScreen) UiDpi.Apply(form);
            if (options.Mica) UiTheme.Apply(form);
            if (options.PrimaryButtons != null)
            {
                for (int i = 0; i < options.PrimaryButtons.Length; i++)
                {
                    Button b = options.PrimaryButtons[i] as Button;
                    if (b != null) UiTheme.MakePrimary(b);
                }
            }
            if (options.NormalizePanels) UiTheme.NormalizePanelBacks(form);
            if (options.Grids != null)
            {
                for (int i = 0; i < options.Grids.Length; i++)
                {
                    if (options.Grids[i] != null) UiTheme.SkinGrid(options.Grids[i]);
                }
            }
            if (options.SkinControls) UiTheme.SkinRecursive(form);
            if (options.AfterSkinned != null) options.AfterSkinned();
        }

        /// <summary>给窗体一键套用 FormNewUI 外观（默认选项）。</summary>
        public static void Prepare(Form form)
        {
            Prepare(form, null);
        }
    }
}
