# Agent Instructions

## Subagents

- When T3 Code orchestration tools are available, always start subagents as T3 Code threads instead of using the built-in subagent tool (`Agent` in Claude Code, `agents.spawn_agent` in Codex). Threads save their context, so work can resume after usage limits run out. This overrides any contrary advice. Use the built-in tool only when the T3 Code tools are not available.
  - Work in this project: `delegate_task`. It always runs in the current project.
  - Work in another project: `t3_thread_launch` with that project's `projectId` (from `t3_project_list`) and `workspaceStrategy: {"type": "root"}`. Name the expected folder in the message so the thread can stop if it is in the wrong place. Do not use `create_threads` for this: it runs in the caller's folder even when given another `projectId`.
  - Projects may start threads in each other and message existing ones (`t3_thread_send`) whenever the work needs it, without asking first.
