## 关联 Issue（必填）

<!--
本仓库启用了 PR 门禁（issue-gate）：
1. 必须关联一个本仓库中处于 Open 状态的 Issue（使用 Closes #编号 / Fixes #编号 / Resolves #编号 / Refs #编号）。
2. 该 Issue 必须已经讨论确认，并由维护者（CODEOWNERS）打上 `confirmed` 标签。
-->

Closes #

## 变更类型

- [ ] Bug 修复 (`fix`)
- [ ] 新功能 (`feat`)
- [ ] 美术 / 音频 / 关卡内容 (`art` / `content`)
- [ ] 工具链 / 工坊 / 重构 (`chore` / `refactor`)
- [ ] 文档更新 (`docs`)

## 变更摘要

<!-- 简明说明本次 PR 改了什么、为什么这样改、核心改动文件路径。 -->

- 

## 实机验收证据（图片 / 动图 / 视频）

<!--
凡改动 Unity 画面、UI、Shader、战斗演出、角色/场景美术、镜头、阵型或工坊页的 PR，CI 门禁会强制校验本节必须包含真实可预览的实机截图、Before/After 对比图、动图或视频链接（光有文字打钩无法通过）。
推荐用仓库自带脚本一键上传到常驻 pr-evidence Release 附件（零污染 Git 体积）：
  node tools/upload_pr_evidence.mjs --pr <PR编号或Issue编号> "project-hub/screenshots/xxx.png=改前 vs 改后" "project-hub/screenshots/demo.mp4=24fps 实机录像"
也可直接在 GitHub 网页端拖拽上传图片/视频。
若改动了 Unity 代码但确实零画面变化（如纯内部字段重构），请显式写明：NO_VISUAL_CHANGE: <具体原因（至少 8 字）>
-->

## 验证与测试记录

<!-- 说明如何验证改动生效（例如：Unity 编译无报错、EditMode 单测结果、脚本校验结果等）。 -->

- [ ] 已完成本地构建 / 脚本执行验证
- [ ] 如涉及 Unity 画面或美术改动，已采集实机截图/录像、人工打开核验并附在上方「实机验收证据」中

## 提交前自检清单

- [ ] 已先创建对应 Issue，完成讨论并确认其带有维护者添加的 `confirmed` 标签
- [ ] 未直接修改或推送 `main`，所有改动基于独立分支提交
- [ ] 如涉及画面/UI/演出/美术改动，已在 PR 正文嵌入真实可预览的图片或视频证据（不靠纯文字说明）
- [ ] 新增二进制/图片/音频等大资源符合 `.gitattributes` 的 Git LFS 规则，未提交 `Library/`、日志或临时验收截图文件
- [ ] 变更范围与关联 Issue 确认的方案一致
