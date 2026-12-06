# 贡献与协作指南（Contributing Guide）

欢迎参与 **《彩虹城堡1·七彩宝石篇》HD-2D 重制项目**！为保证 `main` 分支稳定、方案先达成共识再落地，本仓库实行 **Issue 先行 + 强制 PR 合并** 流程。

## 1. 核心仓库规则

1. **禁止直接向 `main` 推送**：仓库已开启 `main` 分支保护（Ruleset），禁止所有成员直接 push、force push 或删除 `main`，所有改动都必须通过 Pull Request 合并生效。
2. **Bug / Feature 必须先建 Issue 并确认**：
   - 提交 Bug 修复或新功能前，必须先使用仓库提供的 Issue 表单（`Bug 报告` / `新功能 / 改动提案`）创建 Issue（自动附带 `status: discussing` 标签）。
   - 在 Issue 中讨论并敲定方案后，由维护者（`.github/CODEOWNERS` 中的 `@MagicLizi`）为其打上 **`confirmed`** 标签。
3. **PR 自动门禁与 Code Owner 审核**：
   - 每个指向 `main` 的 PR 都会自动运行 `issue-gate` 检查（`.github/workflows/pr-issue-gate.yml`），校验：
     - PR 描述关联了本仓库中处于 Open 状态的 Issue（`Closes #编号` / `Fixes #编号` / `Resolves #编号` / `Refs #编号`）；
     - 该 Issue 已获得由维护者（`CODEOWNERS`）添加的 `confirmed` 标签；
     - PR 模板中的改动摘要等必填项已实质填写。
   - 若维护者在 PR 创建后才给 Issue 打上 `confirmed` 标签，自动化工作流会自动重跑该 PR 的 `issue-gate` 检查。
   - 合并前需至少获得 1 位 Code Owner（`@MagicLizi`）的 Approve 且解决所有 Review 讨论。

## 2. 标准开发流程

```text
创建 Issue（讨论方案） → 维护者打上 confirmed 标签 → 从 main 切出分支开发 → 提 PR 关联 Issue → issue-gate 通过 + 维护者 Approve → 合并进 main
```

### 分支命名约定
- `feat/<issue编号>-<简短英文描述>`：新功能
- `fix/<issue编号>-<简短英文描述>`：Bug 修复
- `art/<issue编号>-<简短英文描述>`：美术 / 像素高清化 / 特效资产
- `audio/<issue编号>-<简短英文描述>`：音频 / Harken Pack 资产
- `chore/<issue编号>-<简短英文描述>` / `docs/<issue编号>-<简短英文描述>`：工具链、构建或文档

### Commit 信息格式
建议使用 Conventional Commits，并在末尾注明关联 Issue：

```text
fix(battle): 修复东塔战斗粒子坐标偏移

- 校准 Effekseer 锚点到角色脚底基准面
- 补充 Play 模式实机截图验证

Refs #12
```

### Git LFS 提醒
- 克隆与开发前请确保已安装并启用 Git LFS（`git lfs install`），不要手动覆盖 `.gitattributes` 中的二进制追踪规则，也不要提交 `unity/Library/`、日志或临时缓存文件。
- 本仓库已通过根目录 `.lfsconfig` 接入 [`fp-super-lfs`](https://github.com/fpgames/fp-super-lfs) 加速下载：**`git clone` / `git lfs pull` 全程免登录零配置**；外部贡献者仅提交代码/配置/场景文本时不受影响；维护者推送新增 LFS 二进制资源时，首次会提示输入 GitHub 用户名与具有写入权限的 Personal Access Token（由本机 Credential Manager 缓存）。
- 若需在 `README.md` 中新增或替换 GitHub 网页展示图，请放入 `docs/assets/`（已在 `.gitattributes` 排除出 LFS），避免网页端裂图。
