> ⚠️ **本仓库已归档，不再维护。** 喊人系统的三个项目已用 `git subtree` 合并到统一仓库 **[shenglihalisen/caller-suite](https://github.com/shenglihalisen/caller-suite)**（公开）。本仓库对应新仓库的 `standalone/` 目录（独立托盘接收端）。后续更新、Issue 与 PR 请前往新仓库；本仓库仅只读保留历史与 Release，供旧版本参考。

> ⚠️ **ARCHIVED — no longer maintained.** Merged via `git subtree` into **[shenglihalisen/caller-suite](https://github.com/shenglihalisen/caller-suite)** (see `standalone/`). Please use the new repo for updates, issues and pull requests.

---
# MQTT 喊人 · 独立版 / MQTT Caller Standalone

不需要安装 ClassIsland，双击即可运行的托盘小工具。收到 MQTT 喊人消息后，在屏幕上弹出通知窗并按需朗读。

## 特点

- 单文件 exe，自带 .NET 运行时，目标电脑无需安装任何依赖
- 启动后驻留系统托盘，无主窗口打扰
- 弹窗样式：圆角、可调不透明度、ClassIsland 风格倒计时条、长文本单向滚动
- 语音朗读（Windows SAPI），支持按消息参数指定朗读次数
- 弹窗位置可选：右下角 / 顶部居中 / 屏幕正中
- 托盘菜单：打开设置、发送测试消息、暂停接收、退出
- 支持开机自启
- 断线自动重连

## 使用方法

1. 双击 `MqttCaller.exe` 启动，托盘出现图标
2. 右键托盘图标 → 打开设置
3. 填写 MQTT 服务器、端口、用户名、密码、项目名、主题
4. 点「保存并连接」，状态变绿即成功
5. 发一条消息试试，弹窗会出现在屏幕右下角

## 消息格式

```json
{"content": "请张三到语文老师办公室", "speech": true, "repeat": 2}
```

| 字段 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `content` | string | 必填 | 显示与朗读的文本 |
| `speech` | bool | true | 是否朗读 |
| `repeat` | int | 1 | 朗读次数（1–10） |

也兼容纯文本消息（整句显示并朗读 1 次）。

完整主题按 `用户名/项目名/主题` 自动拼接，也可在设置里直接指定。

## 配置与日志

- 配置：`%LocalAppData%\MqttCaller\settings.json`
- 日志：`%LocalAppData%\MqttCaller\app.log`（超过 200KB 自动轮转）

凭据只保存在本机，不会上传。

## 自行编译

需要 .NET 8 SDK。

```bash
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -o publish
```

产物：`publish/MqttCaller.exe`（约 44MB）

---

## Overview

A tray utility that receives MQTT call announcements and shows a popup with optional speech. No ClassIsland installation required — just run the exe.

## Features

- Single-file exe with the .NET runtime bundled; nothing to install on the target machine
- Lives in the system tray, no main window
- Popup: rounded corners, adjustable opacity, ClassIsland-style countdown bar, one-way marquee for long text
- Speech via Windows SAPI, with per-message repeat count
- Popup anchor: bottom-right / top-center / screen center
- Tray menu: settings, send test message, pause receiving, exit
- Optional run at Windows startup
- Automatic reconnection

## Usage

Run `MqttCaller.exe`, then right-click the tray icon → settings, fill in broker, port,
credentials, project and topic, and click "Save & Connect".

## Message format

```json
{"content": "Please ask Zhang San to the office", "speech": true, "repeat": 2}
```

| Field | Type | Default | Description |
|---|---|---|---|
| `content` | string | required | Text to display and speak |
| `speech` | bool | true | Whether to speak |
| `repeat` | int | 1 | Speech repetitions (1–10) |

Plain-text payloads are supported too.

## Config and logs

- Settings: `%LocalAppData%\MqttCaller\settings.json`
- Logs: `%LocalAppData%\MqttCaller\app.log` (rotates at 200 KB)

Credentials never leave the local machine.

## Build

Requires .NET 8 SDK. Use the `dotnet publish` command above; the output is a ~44 MB single-file exe.
