use wm_common::{clamp_master_ratio, TilingMode, WmEvent};

use crate::{models::Workspace, wm_state::WmState};

/// Sets the tiling layout mode for `workspace`, queues a redraw and
/// z-order update, and emits `WmEvent::TilingModeChanged`.
pub fn set_tiling_mode(
  workspace: &Workspace,
  tiling_mode: TilingMode,
  state: &mut WmState,
) -> anyhow::Result<()> {
  if workspace.tiling_mode() == tiling_mode {
    return Ok(());
  }

  workspace.set_tiling_mode(tiling_mode);
  queue_workspace_relayout(workspace, state);

  state.emit_event(WmEvent::TilingModeChanged {
    workspace: workspace.to_dto()?,
    new_tiling_mode: tiling_mode,
    master_ratio: workspace.master_ratio(),
  });

  Ok(())
}

/// Cycles the tiling layout mode for `workspace` forward or backward
/// through [`TilingMode::ALL`].
pub fn cycle_tiling_mode(
  workspace: &Workspace,
  reverse: bool,
  state: &mut WmState,
) -> anyhow::Result<()> {
  let next_mode = if reverse {
    workspace.tiling_mode().prev()
  } else {
    workspace.tiling_mode().next()
  };

  set_tiling_mode(workspace, next_mode, state)
}

/// Sets or adjusts the master pane ratio for `workspace`, queues a redraw,
/// and emits `WmEvent::TilingModeChanged`.
pub fn adjust_master_ratio(
  workspace: &Workspace,
  delta: Option<f32>,
  ratio: Option<f32>,
  state: &mut WmState,
) -> anyhow::Result<()> {
  let current = workspace.master_ratio();
  let updated = if let Some(explicit) = ratio {
    clamp_master_ratio(explicit)
  } else if let Some(step) = delta {
    clamp_master_ratio(current + step)
  } else {
    current
  };

  if (updated - current).abs() < f32::EPSILON {
    return Ok(());
  }

  workspace.set_master_ratio(updated);
  queue_workspace_relayout(workspace, state);

  state.emit_event(WmEvent::TilingModeChanged {
    workspace: workspace.to_dto()?,
    new_tiling_mode: workspace.tiling_mode(),
    master_ratio: updated,
  });

  Ok(())
}

fn queue_workspace_relayout(workspace: &Workspace, state: &mut WmState) {
  state
    .pending_sync
    .queue_container_to_redraw(workspace.clone());
  state
    .pending_sync
    .queue_workspace_to_reorder(workspace.clone());
}
