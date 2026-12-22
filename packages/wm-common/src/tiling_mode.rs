use std::{fmt, str::FromStr};

use anyhow::bail;
use clap::ValueEnum;
use serde::{Deserialize, Serialize};

/// Minimum allowed ratio for the master pane in master-based layouts.
pub const MIN_MASTER_RATIO: f32 = 0.2;

/// Maximum allowed ratio for the master pane in master-based layouts.
pub const MAX_MASTER_RATIO: f32 = 0.85;

/// Default ratio for the master pane in master-based layouts.
pub const DEFAULT_MASTER_RATIO: f32 = 0.55;

/// Layout algorithm used to arrange tiling windows inside a workspace.
#[derive(
  Clone,
  Copy,
  Debug,
  Default,
  Deserialize,
  Eq,
  PartialEq,
  Serialize,
  ValueEnum,
)]
#[serde(rename_all = "snake_case")]
#[clap(rename_all = "snake_case")]
pub enum TilingMode {
  /// Manual binary/linear tree split layout.
  #[default]
  Split,
  /// Large primary pane on the left with remaining windows stacked on the
  /// right.
  MasterStack,
  /// Large primary pane on the right with remaining windows stacked on
  /// the left.
  MasterRight,
  /// Large primary pane on top with remaining windows in a row along the
  /// bottom.
  MasterTop,
  /// Large primary pane on the bottom with remaining windows in a row
  /// along the top.
  MasterBottom,
  /// Primary pane centered with secondary windows split across left and
  /// right stacks.
  CenteredMaster,
  /// Primary pane on the left with all secondary windows stacked in a
  /// single deck on the right.
  Deck,
  /// Three equal-width columns with windows distributed round-robin.
  ThreeColumn,
  /// Auto-balanced rows and columns grid.
  Grid,
  /// Single visible window filling the workspace; focus cycling switches
  /// the top window.
  Monocle,
  /// Equal-width side-by-side vertical columns.
  Columns,
  /// Equal-height stacked horizontal rows.
  Rows,
  /// Fibonacci-style alternating horizontal and vertical splits.
  Dwindle,
  /// Binary space partitioning that splits the largest pane along its
  /// longer axis.
  Bsp,
}

impl TilingMode {
  /// All tiling modes in default cycle order.
  pub const ALL: [Self; 14] = [
    Self::Split,
    Self::MasterStack,
    Self::MasterRight,
    Self::MasterTop,
    Self::MasterBottom,
    Self::CenteredMaster,
    Self::Deck,
    Self::ThreeColumn,
    Self::Grid,
    Self::Monocle,
    Self::Columns,
    Self::Rows,
    Self::Dwindle,
    Self::Bsp,
  ];

  /// Returns the next tiling mode in cycle order.
  #[must_use]
  pub fn next(self) -> Self {
    let idx = Self::ALL.iter().position(|mode| *mode == self).unwrap_or(0);
    Self::ALL[(idx + 1) % Self::ALL.len()]
  }

  /// Returns the previous tiling mode in cycle order.
  #[must_use]
  pub fn prev(self) -> Self {
    let idx = Self::ALL.iter().position(|mode| *mode == self).unwrap_or(0);
    Self::ALL[(idx + Self::ALL.len() - 1) % Self::ALL.len()]
  }

  /// Returns the canonical `snake_case` name of this tiling mode.
  #[must_use]
  pub fn as_str(self) -> &'static str {
    match self {
      Self::Split => "split",
      Self::MasterStack => "master_stack",
      Self::MasterRight => "master_right",
      Self::MasterTop => "master_top",
      Self::MasterBottom => "master_bottom",
      Self::CenteredMaster => "centered_master",
      Self::Deck => "deck",
      Self::ThreeColumn => "three_column",
      Self::Grid => "grid",
      Self::Monocle => "monocle",
      Self::Columns => "columns",
      Self::Rows => "rows",
      Self::Dwindle => "dwindle",
      Self::Bsp => "bsp",
    }
  }
}

impl fmt::Display for TilingMode {
  fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
    f.write_str(self.as_str())
  }
}

impl FromStr for TilingMode {
  type Err = anyhow::Error;

  /// Parses a string into a [`TilingMode`].
  fn from_str(unparsed: &str) -> anyhow::Result<Self> {
    match unparsed.trim().to_ascii_lowercase().as_str() {
      "split" => Ok(Self::Split),
      "master_stack" | "master-stack" | "master" => Ok(Self::MasterStack),
      "master_right" | "master-right" | "right" => Ok(Self::MasterRight),
      "master_top" | "master-top" | "top" | "bstack" => {
        Ok(Self::MasterTop)
      }
      "master_bottom" | "master-bottom" | "bottom" => {
        Ok(Self::MasterBottom)
      }
      "centered_master" | "centered-master" | "center" => {
        Ok(Self::CenteredMaster)
      }
      "deck" => Ok(Self::Deck),
      "three_column" | "three-column" | "3col" => Ok(Self::ThreeColumn),
      "grid" => Ok(Self::Grid),
      "monocle" | "full" => Ok(Self::Monocle),
      "columns" | "cols" => Ok(Self::Columns),
      "rows" => Ok(Self::Rows),
      "dwindle" | "spiral" => Ok(Self::Dwindle),
      "bsp" | "binary" => Ok(Self::Bsp),
      _ => bail!("Not a valid tiling mode: {unparsed}"),
    }
  }
}

/// Clamps a master ratio to the supported `[MIN_MASTER_RATIO,
/// MAX_MASTER_RATIO]` range.
#[must_use]
pub fn clamp_master_ratio(ratio: f32) -> f32 {
  if ratio.is_nan() {
    DEFAULT_MASTER_RATIO
  } else {
    ratio.clamp(MIN_MASTER_RATIO, MAX_MASTER_RATIO)
  }
}

#[cfg(test)]
mod tests {
  use super::*;

  #[test]
  fn cycles_through_all_modes_and_wraps() {
    let mut mode = TilingMode::Split;
    for expected in TilingMode::ALL.iter().skip(1) {
      mode = mode.next();
      assert_eq!(mode, *expected);
    }
    assert_eq!(mode.next(), TilingMode::Split);
    assert_eq!(TilingMode::Split.prev(), TilingMode::Bsp);
  }

  #[test]
  fn parses_canonical_and_alias_names() {
    assert_eq!(
      TilingMode::from_str("master-stack").unwrap(),
      TilingMode::MasterStack
    );
    assert_eq!(
      TilingMode::from_str("bstack").unwrap(),
      TilingMode::MasterTop
    );
    assert_eq!(
      TilingMode::from_str("3col").unwrap(),
      TilingMode::ThreeColumn
    );
    assert_eq!(TilingMode::from_str("binary").unwrap(), TilingMode::Bsp);
    assert_eq!(
      TilingMode::from_str("spiral").unwrap(),
      TilingMode::Dwindle
    );
    assert_eq!(
      TilingMode::from_str("centered_master").unwrap(),
      TilingMode::CenteredMaster
    );
    assert!(TilingMode::from_str("invalid_mode").is_err());
  }

  #[test]
  fn clamps_master_ratio_safely() {
    assert_eq!(clamp_master_ratio(0.05), MIN_MASTER_RATIO);
    assert_eq!(clamp_master_ratio(0.99), MAX_MASTER_RATIO);
    assert_eq!(clamp_master_ratio(0.6), 0.6);
    assert_eq!(clamp_master_ratio(f32::NAN), DEFAULT_MASTER_RATIO);
  }
}
