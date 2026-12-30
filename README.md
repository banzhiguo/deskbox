# 桌匣 DeskBox

Windows 桌面整理工具。把桌面图标按程序、文档、图片、压缩包、文件夹、其他收进分类框。

## 运行

```powershell
dotnet publish src\DeskBox.App\DeskBox.App.csproj -c Release -o publish
.\publish\DeskBox.exe
```

按 Win+D 显示桌面时，图标会收进分类框。打开其他窗口后，分类框隐藏，原来的桌面图标恢复。托盘菜单可立即整理、暂停整理、重新扫描、开机自启和退出。

## 自检

```powershell
.\publish\DeskBox.exe --self-check
```

布局保存在 `%LocalAppData%\DeskBox\state.json`。
