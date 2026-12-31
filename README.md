# FormNewUI

现代浅色 WinForms 界面库（v1.1.2）：自带主题令牌与控件皮肤、DPI 缩放引擎、以及一组自绘控件。
零第三方依赖，支持 **net48** 与 **net8.0-windows** 双目标。

![gallery](docs/gallery.png)

## 特性

- **主题皮肤 `UiTheme`**：浅色 Win11 风格设计令牌（底色 / 卡片 / 边框 / 分隔线 / 文本 / 强调色 / 语义色 / 圆角常量）；
  自绘按钮（普通 / 主按钮 / 功能卡片按钮）、复选框、单选框、分组框圆角卡片、圆角面板 `MakeCard`、标签胶囊 `MakePill`、
  圆角外框 `MakeInputBox`、表格皮肤 `SkinGrid`；窗体 DWM 圆角 + Mica（Win11 22H2+ 生效，失败自动回退纯色）。
- **DPI 缩放 `UiDpi`**：按 `DeviceDpi / 96` 一次性等比缩放控件与字体；超出屏幕工作区时整体 FitScale；
  跨屏 `DpiChanged` 自动重算；`CenterScreen` 窗体按实际尺寸显式居中。
- **自绘控件**（全部按逻辑像素换算，随 DPI 缩放）：

| 控件 | 说明 |
|---|---|
| `UiText` | 单行输入框：圆角浅边框 + 内嵌无边框 TextBox；只读/禁用/悬停/聚焦配色；`Text / ReadOnly / TextAlign / MaxLength / SelectAll / FocusInput` |
| `UiCombo` | 下拉框：圆角边框 + 矢量箭头 + 不抢焦点的圆角浮层；支持 `DropDownList / DropDown`，`Items / SelectedIndex / SelectedItem / Text / SelectedIndexChanged / SelectionChangeCommitted / TextChanged / DropDown`，`OpenDropDown / CloseDropDown` |
| `UiNumeric` | 数值框：圆角边框 + 内嵌输入框 + 右侧上下箭头步进；`Value / Minimum / Maximum / DecimalPlaces / Increment / ValueChanged`，支持点击、滚轮、↑↓ 键 |
| `UiProgressBar` | 圆角进度条：浅灰底轨 + 强调色填充 + 条内文字（单行/两行）、`SetText / ClearText / SetMarquee / TextFont` |
| `UiTabs` | 分段胶囊页签：`AddPage(text) → Panel`、`SelectedIndex`、`Selecting`（可取消）、`TabCount / GetPage / GetPageText / SetPageText` |
| `UiList` | 自绘表格：浅灰表头、行高 30、悬停/选中、细分隔线、细滚动条、列宽拖动、键盘上下、Ctrl 多选、多行 Tooltip；`Columns.Add(text,width[,stretch]) / AddRow / SetCell / SetTip / SetSelected / SelectedIndices / ShowFrame / CardEdge` |
| `UiTrackBar` | 时间轴轨道条：区间色带 + 起点/终点标记 + 可拖动滑块；`Minimum / Maximum / Value / SetOverlay(IList<UiTrackSpan>, total, markerStart, markerEnd) / ValueChanged / DragEnded` |
| `UiCropBox` | 图片框选控件：Zoom 显示源帧 + 半透明遮罩 + 选框 8 手柄；`Frame / Aspect / SetSourceSize / SetSelection / SelX·SelY·SelW·SelH / SelectionChanged`；纯几何助手在 `UiCropGeometry` |
| `UiGrid` | DataGridView 工具：`SkinGrid` 配套的末列拖动（`EnableLastColumnDrag / MarkLastColumn`）与末列自适应（`FitLastColumn / EnableLastColumnFit`，自动扣除竖滚动条宽，不出现横向滚动条） |

- **一键装配 `UiForm.Prepare(form, options)`**：
  `卡片分组 → (可选)紧凑卡片 → DPI 缩放 → 窗体外观/Mica → 主按钮 → 面板底色 → 表格皮肤 → 控件皮肤 → 收尾回调`。
  也可按需拆开分别调用 `UiTheme / UiDpi` 的各个步骤（顺序与上一致）。

## 快速开始

```csharp
using FormNewUI;

// 窗体 Initialize 里创建控件（自绘控件直接 new；普通 Button/CheckBox/RadioButton/GroupBox/DataGridView 照常用）
UiText nameBox = new UiText { Location = new Point(80, 24), Size = new Size(220, 26) };
UiCombo typeBox = new UiCombo { Location = new Point(372, 24), Size = new Size(UiTheme.ComboWidth, 26) };
typeBox.Items.Add("A"); typeBox.Items.Add("B"); typeBox.SelectedIndex = 0;
UiNumeric countBox = new UiNumeric { Location = new Point(604, 24), Size = new Size(96, 26), Minimum = 0, Maximum = 999, Value = 12 };
UiProgressBar bar = new UiProgressBar { Location = new Point(80, 120), Size = new Size(420, 26) };
bar.Maximum = 100; bar.Value = 40; bar.SetText("总进度：40%", null);

// 全部控件建好后一键装配（或手写各步骤，顺序见上）
UiForm.Prepare(this, new UiFormOptions
{
    CardGroups = true,          // 分组框改为无标题圆角卡片
    CompactGroupsBy = 0,        // 若沿用旧式「紧凑卡片」布局可设 12
    FitToScreen = true,         // DPI 缩放 + 工作区适配
    Mica = true,                // DWM 圆角 + Mica
    SkinControls = true,        // 按钮 / 复选 / 单选 / 文本框皮肤
    PrimaryButtons = new Control[] { _btnStart },
    Grids = new DataGridView[] { _grid },
    AfterSkinned = delegate { /* 宿主自己的表头 / 列宽 / 按钮重排 */ }
});
```

### 功能卡片按钮的图标

`UiTheme.MakeTile(button, UiTileIconPainter)` 接受一个图标绘制委托（24×24 逻辑网格、单色线性）：

```csharp
UiTheme.MakeTile(_btn, delegate(Graphics g, Rectangle r, Color color)
{
    using (Pen p = new Pen(color, (float)(g.DpiX / 96.0 * 1.8)))
        g.DrawEllipse(p, r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
});
UiTheme.SetSelected(_btn, true);   // 选中态（白底 + 强调色描边 + 左侧竖条）
```

## 引用方式

1. **项目引用**：`<ProjectReference Include="...\FormNewUI\src\FormNewUI\FormNewUI.csproj" />`（net48 / net8.0-windows 均可）。
2. **源码链接（保持宿主单 exe）**：
   ```xml
   <Compile Include="..\..\FormNewUI\src\FormNewUI\**\*.cs"
            Exclude="..\..\FormNewUI\src\FormNewUI\bin\**;..\..\FormNewUI\src\FormNewUI\obj\**"
            Link="UI\%(RecursiveDir)%(Filename)%(Extension)" />
   ```
3. 编译产物：`dotnet build -c Release` 后得到 `FormNewUI.dll`（net48 与 net8.0-windows 各一份），可直接被其它工程引用。

## 高 DPI 配置

- **net48**：`App.config` 增加
  ```xml
  <System.Windows.Forms.ApplicationConfigurationSection>
    <add key="DpiAwareness" value="PerMonitorV2" />
  </System.Windows.Forms.ApplicationConfigurationSection>
  ```
- **net8.0-windows**：csproj 设 `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>` 并使用 `ApplicationConfiguration.Initialize()`。

## 目录结构

```
FormNewUI/
├─ FormNewUI.sln
├─ src/FormNewUI/               类库（net48;net8.0-windows）
│  ├─ UiTheme.cs               主题令牌 + 皮肤绘制/挂接 + DWM
│  ├─ UiDpi.cs                 DPI 缩放引擎
│  ├─ UiForm.cs                一键装配 UiForm.Prepare / UiFormOptions
│  ├─ UiGrid.cs                表格末列拖动 / 自适应
│  ├─ UiVersion.cs             版本常量
│  └─ Controls/                自绘控件：UiText / UiCombo / UiNumeric / UiProgressBar /
│                              UiTabs / UiList / UiTrackBar / UiCropBox / UiCropGeometry
├─ samples/FormNewUI.Demo/     演示程序（net48 + net8.0-windows；--shot <png> 可截图）
├─ tests/FormNewUI.Tests/      冒烟 / 行为测试（net48 + net8.0-windows）
└─ docs/gallery.png            演示截图
```

## 构建与测试

```bash
cd FormNewUI
dotnet build FormNewUI.sln -c Release
dotnet run --project tests/FormNewUI.Tests -c Release -f net8.0-windows
# 或直接运行 tests/FormNewUI.Tests/bin/Release/net48/FormNewUI.Tests.exe
# 演示：samples/FormNewUI.Demo/bin/Release/net8.0-windows/FormNewUIDemo.exe（加 --shot out.png 只出截图）
```
