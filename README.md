# 桌布待辦提醒器 (DeskTodo)

常駐在 Windows 桌面層的待辦提醒工具：定時跳 Windows 通知與提示音、在桌面顯示可一鍵複製的提醒文字、未完成會自動再提醒，還有一個可以揍的紓壓小沙包。

## 下載安裝
到 [Releases](https://github.com/yee645/desktop-todo-reminder/releases/latest) 下載 `DeskTodo-win-Setup.exe` 執行即可。之後有新版本會自動更新。

> 安裝檔尚未數位簽章，第一次執行時 Windows SmartScreen 可能出現警告，請按「其他資訊」→「仍要執行」。

## 開發
- 需求：Windows、.NET 8 SDK
- 執行：`dotnet run --project src/DeskTodo`
- 發佈新版：推送標籤，例如 `git tag v0.1.0 && git push origin v0.1.0`，GitHub Actions 會自動打包並建立 Release。

規格見 [docs/SPEC.md](docs/SPEC.md)。
