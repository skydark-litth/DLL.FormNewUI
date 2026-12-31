# Changelog

## 1.1.2 (2026-12-31)

自绘复选框文字对齐：

- `UiTheme.DrawCheck` 改为读取 `CheckBox.TextAlign`：`MiddleRight` / `TopRight` / `BottomRight` 使用 `TextFormatFlags.Right` 并右内缩 2 逻辑像素；居中对齐使用 `HorizontalCenter`；其余默认左对齐。
- `UiVersion.Value` 与 `FormNewUI.csproj` 的 `<Version>` 改为 `1.1.2`（`AssemblyVersion` / `FileVersion` 保持 `1.1.0.0`）。

## 1.1.1 (2026-12-31)

表格表头视觉细节：

- `UiList` 新增 `DrawHeaderDividers`：`DrawAsCard` 与 `OnPaint` 两处在表头列间画 `0xD8D9DC` 灰色细线（上下留白 7 逻辑像素、末列不画）。
- `UiTheme.SkinGrid` 增加表头 `CellPainting` 自绘列间分隔线（`e.Handled = true`），与 `UiList` 保持一致。
- `UiVersion.Value` 与 `FormNewUI.csproj` 的 `<Version>` 改为 `1.1.1`（`AssemblyVersion` / `FileVersion` 保持 `1.1.0.0`）。

## 1.1.0 (2026-12-31)

全量更名，无功能改动：

- 项目名 `NewFormUI` → `FormNewUI`：目录 `X://<项目根>//FormNewUI//`、`FormNewUI.sln`、`src\FormNewUI\FormNewUI.csproj`、
  `samples\FormNewUI.Demo`、`tests\FormNewUI.Tests` 同步更名；程序集与根命名空间改为 `FormNewUI`（`using FormNewUI;`）。
- `UiVersion.Value` 改为 `1.1.0`；Demo 输出 `FormNewUIDemo.exe`。
- 使用方需同步：`using NewFormUI;` → `using FormNewUI;`；源码链接路径 `..\..\NewFormUI\src\NewFormUI\**\*.cs`
  → `..\..\FormNewUI\src\FormNewUI\**\*.cs`（`Exclude` 路径同改）。

## 1.0.0 (2026-12-31)

首个独立版本，自 FixVideoTimeLine v3.6 的 UI 层抽离并统一命名为 `Ui*`：

- 新增类库工程 `FormNewUI`（SDK 风格，目标框架 `net48;net8.0-windows`，零第三方依赖）。
- 主题与皮肤 `UiTheme`：浅色 Win11 风格设计令牌、按钮（普通/主按钮/功能卡片按钮）/复选框/单选框/分组圆角卡片/表格皮肤、
  圆角面板 `MakeCard`、标签胶囊 `MakePill`、圆角外框 `MakeInputBox`、DWM 圆角 + Mica。
- DPI 缩放 `UiDpi`：`DeviceDpi/96` 一次缩放、工作区 FitScale、跨屏 `DpiChanged`、`CenterScreen` 显式居中。
- 自绘控件：`UiText`、`UiCombo`、`UiNumeric`、`UiProgressBar`、`UiTabs`、`UiList`、`UiTrackBar`、`UiCropBox`
  以及裁切几何助手 `UiCropGeometry`；一键装配入口 `UiForm.Prepare` / `UiFormOptions`；表格末列工具 `UiGrid`。
- 去业务化：移除内置 `TileIcon` 枚举与 6 个业务图标绘制（改由宿主用 `UiTileIconPainter` 绘制委托提供）；
  `UiTrackBar` 用通用 `UiTrackSpan` 替代业务区间类型；`UiCropBox` 不再依赖业务裁切规划器。
- Demo 工程 `samples/FormNewUI.Demo` 与测试工程 `tests/FormNewUI.Tests`（双目标）。
- 新增 `记忆.md`：主题令牌 / 控件 API / 装配顺序 / 高 DPI / 布局踩坑 / 验证方法的使用与开发记忆手册。
