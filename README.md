# Msmapwr File Explorer

面向 Windows 11 x64 的双栏文件管理器原型，使用 C#、WinUI 3 和 Fluent Design。

## 开发环境

项目使用 .NET 11 SDK，已用 WinApp CLI 0.8.0 验证。启用 Windows 开发人员模式后，在仓库根目录运行：

```powershell
dotnet build -p:Platform=x64
winapp run . --arch x64 --devtools off
winapp run . --arch x64 -c Release --devtools off
```

## 原型范围

- 首先验证本地磁盘的双栏浏览、冷启动和目录切换。
- 随后在专用测试目录验证可取消的批量复制和移动。
- 使用 Release 构建，在同一台电脑和同一批文件上与 Windows 资源管理器对比。
