# GitHub Release 同时提供 ZIP 安装包与散文件

- 状态：已接受
- 日期：2026-12-17
- 当时项目版本：1.20.0
- 相关文件：`9.SRC/README_ZH.md`、`9.SRC/README_EN.md`、`9.SRC/README.md`、`TOOLS/scripts/package-release-zip.py`、`8.TEST/CI-CD/check-release-zip.py`、`6.SPEC/001-总体规范.md`、`3.DOCS/087-R`

## 背景

2026-12-17 收到的评论指出：README 安装第 2 步要求把 `sts2_statsthespire_local` 文件夹放入 `mods/`，但 GitHub Release `v1.20.0` 只提供 7 个散文件，没有该文件夹，也没有压缩包。用户要安装时只能自行创建文件夹并逐个下载文件。

实测确认 7 个必需文件都在，问题在交付形态与说明不一致。项目需要一种分发方式，让“下载 → 解压到 mods → 启动游戏”直接成立，同时不能让已有散文件下载链接或脚本失效。

## 决策

GitHub Release 的安装分发同时提供两种形式：新增 `sts2_statsthespire_local-<version>.zip`，压缩包只有唯一顶层目录 `sts2_statsthespire_local/`，内含 README 文件清单所列的 7 个文件；原来逐个下载的 7 个散文件继续保留。用户文档把 ZIP 安装放在第 2 步，并说明逐个下载时如何手动创建文件夹。

ZIP 从 `10.OUTPUT/<version>/` 的 7 个同名文件生成；发布前用独立脚本解包并与目录逐字节比较。Release 的发布说明和作为附件提供的 README 必须同步更新。产品版本号与标签不因这次分发修正而变化。

## 备选方案

### 只改 README，要求用户自行创建文件夹

否决。这样能消除错误描述，但用户仍要逐个下载 7 个文件并手工建目录；评论者提出的不便没有解决。

### 只保留 ZIP，删除散文件附件

否决。旧链接、下载脚本或只取 DLL/PCK 的维护流程会失效；散文件的存在不影响 ZIP 的易用性。

### 为修正分发新建 1.20.1 并重新发布

否决。产品代码与二进制没有变化，新建版本会要求重新构建、复验和修改多处版本号；用户要求修正当前 Release 的分发材料。

### 把 ZIP 放到版本标签的 git 仓库或重新移动标签

否决。标签应保持发布时源码快照，Release 资产才是下载入口；本次只新增 Release 附件与更新 Release 说明。历史 `v1.15.x` Release 不改写。

## 后果

### 获益

- 新用户下载一个 ZIP 并解压到 `mods/`，就能得到 README 文件结构所示的 `mods/sts2_statsthespire_local/`。
- 原有散文件链接保留，下载方式可以选择。
- 发布前有可执行的 ZIP 结构和逐字节校验，避免 README 与附件再次漂移。

### 代价

- Release 多一个约 1 MB 的 ZIP 附件；同一批文件同时以两种形式存在。
- 以后更新 README 或任意安装文件时，必须重新生成 ZIP 并同时替换 Release 的 README 附件与发布说明。
- 旧版本 Release 的附件仍保留历史形态，不回溯修正。

### 下游规则

- 每次 GitHub Release 必须包含一个顶层目录为 `sts2_statsthespire_local/` 的 ZIP，内含 SP-001 起安装清单规定的全部 7 个文件。
- 不得把文件直接放在 ZIP 根目录，也不得产生第二层同名文件夹。
- README 和 Release 说明必须写明 ZIP 文件名、解压目标和顶层目录；不得把待创建的文件夹写成下载后现成的对象。
- 逐个下载散文件时，说明必须给出创建 `mods/sts2_statsthespire_local/` 并放入全部 7 个文件的步骤。
- 发布后修改 README 或打包内容时，必须同步更新 Release 说明和作为附件提供的 README，并重新运行 ZIP 校验；不得移动已发布标签。
