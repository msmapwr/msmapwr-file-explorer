# Msmapwr File Explorer

Windows 11 x64 双栏本地文件管理器原型，使用 C#、WinUI 3 和系统 Fluent 控件。

## 运行

安装 .NET 11 SDK 和 WinApp CLI，开启 Windows 开发人员模式。在仓库根目录执行：

```powershell
winapp run . --arch x64 --devtools off
```

性能验证使用 Release 配置：

```powershell
winapp run . -c Release --arch x64 --devtools off
```

## 使用双栏

- 两栏分别维护地址、选择、历史和排序。输入本地绝对路径，按 Enter 导航。双击或选中后按 Enter 打开目录或文件。F6 将焦点移到另一栏的地址框。
- Ctrl+L 选中当前栏地址，Esc 撤销尚未确认的地址编辑。Alt+← 后退，Alt+→ 前进，Alt+↑ 返回上一级，F5 刷新当前栏。
- 切换排序时沿用已加载的列表并保留多选。底部显示选中数量。文件在外部发生变化时按 F5 重新读取目录。
- 使用后退、前进、上一级和刷新按钮浏览。列表显示文件名、文件夹类型或大小、修改时间。排序优先列出文件夹，可选名称升序、大小降序或修改时间降序。
- 在来源栏用 Ctrl 或 Shift 多选，确认两栏的地址，点击来源栏的“复制到对栏”或“移动到对栏”。Windows 负责传输进度、冲突处理与取消。传输中可以继续浏览。
- 取消后，两栏会刷新。已经完成的项目可能留在目标端，移动时请同时检查两端。底部状态显示本批操作的结果。

## 开发与验证

[开发计划与验收记录](DEVELOPMENT_PLAN.md) 说明实施顺序、测试数据、性能基线和测量限制。项目规则见 [AGENTS.md](AGENTS.md)。
