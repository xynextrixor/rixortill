use wm_common::{clamp_master_ratio, TilingMode};
use wm_platform::Rect;

/// Computes the target rectangle for the window at `index` out of `count`
/// tiling windows within `area` for the given [`TilingMode`].
///
/// For [`TilingMode::Split`], callers should normally use tree-based split
/// sizing; if called directly, this falls back to equal columns.
#[must_use]
pub fn compute_layout_rect(
  mode: TilingMode,
  area: &Rect,
  horizontal_gap: i32,
  vertical_gap: i32,
  index: usize,
  count: usize,
  master_ratio: f32,
) -> Rect {
  if count <= 1 || index >= count {
    return area.clone();
  }

  let h_gap = horizontal_gap.max(0);
  let v_gap = vertical_gap.max(0);
  let ratio = clamp_master_ratio(master_ratio);

  match mode {
    TilingMode::Monocle => area.clone(),
    TilingMode::Split | TilingMode::Columns => {
      compute_columns(area, h_gap, index, count)
    }
    TilingMode::Rows => compute_rows(area, v_gap, index, count),
    TilingMode::MasterStack => {
      compute_master_stack(area, h_gap, v_gap, index, count, ratio)
    }
    TilingMode::MasterRight => {
      compute_master_right(area, h_gap, v_gap, index, count, ratio)
    }
    TilingMode::MasterTop => {
      compute_master_top(area, h_gap, v_gap, index, count, ratio)
    }
    TilingMode::MasterBottom => {
      compute_master_bottom(area, h_gap, v_gap, index, count, ratio)
    }
    TilingMode::CenteredMaster => {
      compute_centered_master(area, h_gap, v_gap, index, count, ratio)
    }
    TilingMode::Deck => compute_deck(area, h_gap, index, count, ratio),
    TilingMode::ThreeColumn => {
      compute_three_column(area, h_gap, v_gap, index, count)
    }
    TilingMode::Grid => compute_grid(area, h_gap, v_gap, index, count),
    TilingMode::Dwindle => {
      compute_dwindle(area, h_gap, v_gap, index, count)
    }
    TilingMode::Bsp => compute_bsp(area, h_gap, v_gap, index, count),
  }
}

/// Computes rectangles for all `count` tiling windows in the given
/// [`TilingMode`].
#[must_use]
#[allow(dead_code)]
pub fn compute_layout_rects(
  mode: TilingMode,
  area: &Rect,
  horizontal_gap: i32,
  vertical_gap: i32,
  count: usize,
  master_ratio: f32,
) -> Vec<Rect> {
  (0..count)
    .map(|index| {
      compute_layout_rect(
        mode,
        area,
        horizontal_gap,
        vertical_gap,
        index,
        count,
        master_ratio,
      )
    })
    .collect()
}

/// Splits a 1D span into `count` integer segments separated by `gap`,
/// distributing any remainder pixels to the leading segments so the final
/// segment always aligns cleanly with the end of the span.
#[allow(clippy::cast_possible_truncation, clippy::cast_possible_wrap)]
fn divide_span(
  total: i32,
  gap: i32,
  index: usize,
  count: usize,
) -> (i32, i32) {
  let count_i32 = count.max(1) as i32;
  let total_gap = gap.saturating_mul(count_i32 - 1);
  let available = (total - total_gap).max(count_i32);
  let base = available / count_i32;
  let rem = available % count_i32;
  let index_i32 = index as i32;

  let offset = index_i32 * (base + gap) + index_i32.min(rem);
  let size = base + i32::from(index_i32 < rem);
  (offset, size)
}

fn compute_columns(
  area: &Rect,
  h_gap: i32,
  index: usize,
  count: usize,
) -> Rect {
  let (dx, width) = divide_span(area.width(), h_gap, index, count);
  Rect::from_xy(area.x() + dx, area.y(), width, area.height())
}

fn compute_rows(
  area: &Rect,
  v_gap: i32,
  index: usize,
  count: usize,
) -> Rect {
  let (dy, height) = divide_span(area.height(), v_gap, index, count);
  Rect::from_xy(area.x(), area.y() + dy, area.width(), height)
}

#[allow(clippy::cast_precision_loss, clippy::cast_possible_truncation)]
fn compute_master_stack(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
  ratio: f32,
) -> Rect {
  let available_width = (area.width() - h_gap).max(2);
  let master_width = ((available_width as f32) * ratio).round() as i32;
  let master_width = master_width.clamp(1, available_width - 1);
  let stack_width = available_width - master_width;

  if index == 0 {
    return Rect::from_xy(area.x(), area.y(), master_width, area.height());
  }

  let stack_count = count - 1;
  let stack_index = index - 1;
  let (dy, height) =
    divide_span(area.height(), v_gap, stack_index, stack_count);

  Rect::from_xy(
    area.x() + master_width + h_gap,
    area.y() + dy,
    stack_width,
    height,
  )
}

#[allow(clippy::cast_precision_loss, clippy::cast_possible_truncation)]
fn compute_master_right(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
  ratio: f32,
) -> Rect {
  let available_width = (area.width() - h_gap).max(2);
  let master_width = ((available_width as f32) * ratio).round() as i32;
  let master_width = master_width.clamp(1, available_width - 1);
  let stack_width = available_width - master_width;

  if index == 0 {
    return Rect::from_xy(
      area.x() + stack_width + h_gap,
      area.y(),
      master_width,
      area.height(),
    );
  }

  let (dy, height) =
    divide_span(area.height(), v_gap, index - 1, count - 1);
  Rect::from_xy(area.x(), area.y() + dy, stack_width, height)
}

#[allow(clippy::cast_precision_loss, clippy::cast_possible_truncation)]
fn compute_master_top(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
  ratio: f32,
) -> Rect {
  let available_height = (area.height() - v_gap).max(2);
  let master_height = ((available_height as f32) * ratio).round() as i32;
  let master_height = master_height.clamp(1, available_height - 1);
  let row_height = available_height - master_height;

  if index == 0 {
    return Rect::from_xy(area.x(), area.y(), area.width(), master_height);
  }

  let (dx, width) = divide_span(area.width(), h_gap, index - 1, count - 1);
  Rect::from_xy(
    area.x() + dx,
    area.y() + master_height + v_gap,
    width,
    row_height,
  )
}

#[allow(clippy::cast_precision_loss, clippy::cast_possible_truncation)]
fn compute_master_bottom(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
  ratio: f32,
) -> Rect {
  let available_height = (area.height() - v_gap).max(2);
  let master_height = ((available_height as f32) * ratio).round() as i32;
  let master_height = master_height.clamp(1, available_height - 1);
  let row_height = available_height - master_height;

  if index == 0 {
    return Rect::from_xy(
      area.x(),
      area.y() + row_height + v_gap,
      area.width(),
      master_height,
    );
  }

  let (dx, width) = divide_span(area.width(), h_gap, index - 1, count - 1);
  Rect::from_xy(area.x() + dx, area.y(), width, row_height)
}

#[allow(clippy::cast_precision_loss, clippy::cast_possible_truncation)]
fn compute_deck(
  area: &Rect,
  h_gap: i32,
  index: usize,
  count: usize,
  ratio: f32,
) -> Rect {
  if count <= 1 {
    return area.clone();
  }

  let available_width = (area.width() - h_gap).max(2);
  let master_width = ((available_width as f32) * ratio).round() as i32;
  let master_width = master_width.clamp(1, available_width - 1);
  let deck_width = available_width - master_width;

  if index == 0 {
    Rect::from_xy(area.x(), area.y(), master_width, area.height())
  } else {
    Rect::from_xy(
      area.x() + master_width + h_gap,
      area.y(),
      deck_width,
      area.height(),
    )
  }
}

fn compute_three_column(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
) -> Rect {
  let cols = count.min(3);
  let col = index % cols;
  let row = index / cols;
  let rows_in_col = (count + cols - 1 - col) / cols;

  let (dx, width) = divide_span(area.width(), h_gap, col, cols);
  let (dy, height) = divide_span(area.height(), v_gap, row, rows_in_col);
  Rect::from_xy(area.x() + dx, area.y() + dy, width, height)
}

fn compute_bsp(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
) -> Rect {
  let mut panes = Vec::with_capacity(count);
  panes.push(area.clone());

  while panes.len() < count {
    let best = panes
      .iter()
      .enumerate()
      .max_by_key(|(_, rect)| {
        i64::from(rect.width().max(0)) * i64::from(rect.height().max(0))
      })
      .map_or(0, |(idx, _)| idx);

    let pane = panes.remove(best);
    if pane.width() >= pane.height() {
      let avail = (pane.width() - h_gap).max(2);
      let first_w = avail / 2;
      let second_w = avail - first_w;
      let first =
        Rect::from_xy(pane.x(), pane.y(), first_w, pane.height());
      let second = Rect::from_xy(
        pane.x() + first_w + h_gap,
        pane.y(),
        second_w,
        pane.height(),
      );
      panes.insert(best, second);
      panes.insert(best, first);
    } else {
      let avail = (pane.height() - v_gap).max(2);
      let first_h = avail / 2;
      let second_h = avail - first_h;
      let first = Rect::from_xy(pane.x(), pane.y(), pane.width(), first_h);
      let second = Rect::from_xy(
        pane.x(),
        pane.y() + first_h + v_gap,
        pane.width(),
        second_h,
      );
      panes.insert(best, second);
      panes.insert(best, first);
    }
  }

  panes.get(index).cloned().unwrap_or_else(|| area.clone())
}

#[allow(clippy::cast_precision_loss, clippy::cast_possible_truncation)]
fn compute_centered_master(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
  ratio: f32,
) -> Rect {
  if count == 2 {
    return compute_master_stack(area, h_gap, v_gap, index, count, ratio);
  }

  let available_width = (area.width() - h_gap * 2).max(3);
  let master_width = ((available_width as f32) * ratio).round() as i32;
  let master_width = master_width.clamp(1, available_width - 2);
  let side_total = available_width - master_width;
  let left_width = side_total / 2;
  let right_width = side_total - left_width;

  let master_x = area.x() + left_width + h_gap;
  if index == 0 {
    return Rect::from_xy(master_x, area.y(), master_width, area.height());
  }

  // Odd indices (1, 3, ...) populate the right stack; even indices (2, 4,
  // ...) populate the left stack so window order radiates outward evenly.
  let secondary = index - 1;
  let total_secondary = count - 1;
  let is_right = secondary % 2 == 0;
  let stack_index = secondary / 2;

  if is_right {
    let right_count = total_secondary.div_ceil(2);
    let (dy, height) =
      divide_span(area.height(), v_gap, stack_index, right_count);
    Rect::from_xy(
      master_x + master_width + h_gap,
      area.y() + dy,
      right_width,
      height,
    )
  } else {
    let left_count = total_secondary / 2;
    let (dy, height) =
      divide_span(area.height(), v_gap, stack_index, left_count);
    Rect::from_xy(area.x(), area.y() + dy, left_width, height)
  }
}

#[allow(
  clippy::cast_precision_loss,
  clippy::cast_possible_truncation,
  clippy::cast_sign_loss
)]
fn compute_grid(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
) -> Rect {
  let cols = (count as f64).sqrt().ceil() as usize;
  let rows = count.div_ceil(cols);
  let row = index / cols;
  let col = index % cols;

  let items_in_row = if row == rows - 1 {
    count - row * cols
  } else {
    cols
  };

  let (dx, width) = divide_span(area.width(), h_gap, col, items_in_row);
  let (dy, height) = divide_span(area.height(), v_gap, row, rows);

  Rect::from_xy(area.x() + dx, area.y() + dy, width, height)
}

fn compute_dwindle(
  area: &Rect,
  h_gap: i32,
  v_gap: i32,
  index: usize,
  count: usize,
) -> Rect {
  let mut remaining = area.clone();

  for step in 0..=index {
    let is_last = step == count - 1;
    if is_last {
      return remaining;
    }

    let split_horizontally = step % 2 == 0;
    if split_horizontally {
      let avail = (remaining.width() - h_gap).max(2);
      let first_w = avail / 2;
      let second_w = avail - first_w;

      if step == index {
        return Rect::from_xy(
          remaining.x(),
          remaining.y(),
          first_w,
          remaining.height(),
        );
      }

      remaining = Rect::from_xy(
        remaining.x() + first_w + h_gap,
        remaining.y(),
        second_w,
        remaining.height(),
      );
    } else {
      let avail = (remaining.height() - v_gap).max(2);
      let first_h = avail / 2;
      let second_h = avail - first_h;

      if step == index {
        return Rect::from_xy(
          remaining.x(),
          remaining.y(),
          remaining.width(),
          first_h,
        );
      }

      remaining = Rect::from_xy(
        remaining.x(),
        remaining.y() + first_h + v_gap,
        remaining.width(),
        second_h,
      );
    }
  }

  remaining
}

#[cfg(test)]
mod tests {
  use super::*;

  fn area() -> Rect {
    Rect::from_xy(0, 0, 1000, 600)
  }

  #[test]
  fn single_window_always_fills_area() {
    let a = area();
    for mode in TilingMode::ALL {
      assert_eq!(compute_layout_rect(mode, &a, 10, 10, 0, 1, 0.55), a);
    }
  }

  #[test]
  fn columns_and_rows_tile_exact_bounds() {
    let a = area();
    let cols =
      compute_layout_rects(TilingMode::Columns, &a, 10, 10, 3, 0.55);
    assert_eq!(cols.len(), 3);
    assert_eq!(cols[0].left, 0);
    assert_eq!(cols[2].right, 1000);
    assert_eq!(cols[1].left - cols[0].right, 10);
    assert_eq!(cols[2].left - cols[1].right, 10);

    let rows = compute_layout_rects(TilingMode::Rows, &a, 10, 10, 3, 0.55);
    assert_eq!(rows.len(), 3);
    assert_eq!(rows[0].top, 0);
    assert_eq!(rows[2].bottom, 600);
    assert_eq!(rows[1].top - rows[0].bottom, 10);
  }

  #[test]
  fn master_stack_splits_primary_and_secondary() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::MasterStack, &a, 10, 10, 3, 0.6);
    assert_eq!(rects[0].left, 0);
    assert_eq!(rects[0].height(), 600);
    assert_eq!(rects[0].width(), 594);
    assert_eq!(rects[1].left, 604);
    assert_eq!(rects[1].right, 1000);
    assert_eq!(rects[2].bottom, 600);
    assert_eq!(rects[2].top - rects[1].bottom, 10);
  }

  #[test]
  fn centered_master_places_primary_in_center() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::CenteredMaster, &a, 10, 10, 4, 0.5);
    // Master is in the middle; index 1 is right, index 2 is left, index 3
    // is right bottom.
    assert!(rects[2].right < rects[0].left);
    assert!(rects[0].right < rects[1].left);
    assert_eq!(rects[2].left, 0);
    assert_eq!(rects[1].right, 1000);
    assert_eq!(rects[3].right, 1000);
    assert_eq!(rects[3].bottom, 600);
  }

  #[test]
  fn grid_expands_incomplete_last_row() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::Grid, &a, 10, 10, 3, 0.55);
    assert_eq!(rects[0].top, rects[1].top);
    assert_eq!(rects[0].left, 0);
    assert_eq!(rects[1].right, 1000);
    // Single item on second row spans full width.
    assert_eq!(rects[2].left, 0);
    assert_eq!(rects[2].right, 1000);
    assert_eq!(rects[2].bottom, 600);
  }

  #[test]
  fn monocle_gives_every_window_full_area() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::Monocle, &a, 10, 10, 4, 0.55);
    assert!(rects.iter().all(|rect| *rect == a));
  }

  #[test]
  fn dwindle_spirals_without_leaving_area() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::Dwindle, &a, 10, 10, 4, 0.55);
    assert_eq!(rects[0].height(), 600);
    assert_eq!(rects[1].right, 1000);
    assert_eq!(rects[2].bottom, 600);
    assert_eq!(rects[3].right, 1000);
    assert_eq!(rects[3].bottom, 600);
    assert!(rects[0].width() > rects[2].width());
    assert!(rects[1].height() > rects[3].height());
  }

  #[test]
  fn master_right_top_and_bottom_orient_primary_correctly() {
    let a = area();

    let right =
      compute_layout_rects(TilingMode::MasterRight, &a, 10, 10, 3, 0.6);
    assert_eq!(right[0].right, 1000);
    assert_eq!(right[0].height(), 600);
    assert_eq!(right[1].left, 0);
    assert_eq!(right[2].bottom, 600);

    let top =
      compute_layout_rects(TilingMode::MasterTop, &a, 10, 10, 3, 0.6);
    assert_eq!(top[0].top, 0);
    assert_eq!(top[0].width(), 1000);
    assert_eq!(top[1].left, 0);
    assert_eq!(top[2].right, 1000);
    assert_eq!(top[1].bottom, 600);

    let bottom =
      compute_layout_rects(TilingMode::MasterBottom, &a, 10, 10, 3, 0.6);
    assert_eq!(bottom[0].bottom, 600);
    assert_eq!(bottom[0].width(), 1000);
    assert_eq!(bottom[1].top, 0);
    assert_eq!(bottom[2].right, 1000);
  }

  #[test]
  fn deck_stacks_all_secondary_windows_in_same_rect() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::Deck, &a, 10, 10, 4, 0.55);
    assert_eq!(rects[0].left, 0);
    assert_eq!(rects[1], rects[2]);
    assert_eq!(rects[2], rects[3]);
    assert_eq!(rects[1].right, 1000);
    assert_eq!(rects[1].left - rects[0].right, 10);
  }

  #[test]
  fn three_column_distributes_windows_round_robin() {
    let a = area();
    let rects =
      compute_layout_rects(TilingMode::ThreeColumn, &a, 10, 10, 4, 0.55);
    assert_eq!(rects[0].left, 0);
    assert_eq!(rects[2].right, 1000);
    // Fourth window wraps into the first column below window 0.
    assert_eq!(rects[3].left, rects[0].left);
    assert_eq!(rects[3].width(), rects[0].width());
    assert_eq!(rects[3].bottom, 600);
    assert_eq!(rects[3].top - rects[0].bottom, 10);
  }

  #[test]
  fn bsp_fills_workspace_with_balanced_panes() {
    let a = area();
    let rects = compute_layout_rects(TilingMode::Bsp, &a, 10, 10, 4, 0.55);
    assert_eq!(rects.len(), 4);
    assert_eq!(rects[0].left, 0);
    assert_eq!(rects[0].top, 0);
    assert_eq!(rects[3].right, 1000);
    assert_eq!(rects[3].bottom, 600);
    // Every pane stays strictly inside the target area.
    for rect in &rects {
      assert!(rect.left >= 0 && rect.right <= 1000);
      assert!(rect.top >= 0 && rect.bottom <= 600);
      assert!(rect.width() > 0 && rect.height() > 0);
    }
  }
}
