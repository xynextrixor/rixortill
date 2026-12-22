# RixorTill

A multi-mode tiling window manager for Windows and macOS, forked from [GlazeWM](https://github.com/glzr-io/glazewm) (GPL-3.0).

## Tiling Modes

Each workspace can run its own tiling layout mode and master ratio, switchable live via keybindings or the CLI:

| Mode | Aliases | Layout |
| --- | --- | --- |
| `split` | — | Classic manual horizontal/vertical tree splits |
| `master_stack` | `master-stack`, `master` | Primary pane on the left (`master_ratio`), remaining windows stacked vertically on the right |
| `master_right` | `master-right`, `right` | Primary pane on the right (`master_ratio`), remaining windows stacked vertically on the left |
| `master_top` | `master-top`, `top`, `bstack` | Primary pane across the top (`master_ratio`), remaining windows in a row along the bottom |
| `master_bottom` | `master-bottom`, `bottom` | Secondary windows in a row along the top, primary pane spanning the bottom (`master_ratio`) |
| `centered_master` | `centered-master`, `center` | Primary pane centered (`master_ratio`), secondary windows alternating between left and right stacks |
| `deck` | — | Primary pane on the left (`master_ratio`), all secondary windows stacked in a single deck on the right |
| `three_column` | `three-column`, `3col` | Three equal-width columns with windows distributed round-robin |
| `grid` | — | Auto-balanced rows and columns (incomplete last row fills the full width) |
| `monocle` | `full` | Every tiling window fills the workspace; focus cycling brings the active window to the front |
| `columns` | `cols` | Equal-width side-by-side vertical columns |
| `rows` | — | Equal-height stacked horizontal rows |
| `dwindle` | `spiral` | Fibonacci-style alternating horizontal and vertical splits |
| `bsp` | `binary` | Binary space partitioning that always splits the largest pane along its longer axis |

## Configuration

Default config path: `%userprofile%\.rixortill\config.yaml` (override with `--config` or `RIXORTILL_CONFIG_PATH`).

```yaml
general:
  default_tiling_mode: 'master_stack'
  default_master_ratio: 0.55

workspaces:
  - name: '1'
    tiling_mode: 'master_stack'
  - name: '2'
    tiling_mode: 'grid'
  - name: '3'
    tiling_mode: 'dwindle'
  - name: '4'
    tiling_mode: 'centered_master'
  - name: '5'
    tiling_mode: 'columns'
  - name: '6'
    tiling_mode: 'rows'
  - name: '7'
    tiling_mode: 'monocle'
  - name: '8'
    tiling_mode: 'split'
```

## CLI & IPC Commands

```sh
# Switch layout mode on the active workspace
rixortill command set-tiling-mode grid
rixortill command set-tiling-mode master_stack
rixortill command cycle-tiling-mode
rixortill command cycle-tiling-mode --reverse

# Adjust or set the master pane ratio (clamped to 0.2..=0.85)
rixortill command adjust-master-ratio --delta 0.05
rixortill command adjust-master-ratio --delta -0.05
rixortill command adjust-master-ratio --ratio 0.6

# Query the active workspace's tiling mode & ratio
rixortill query tiling-mode

# Subscribe to mode change events
rixortill sub -e tiling_mode_changed
```

## Default Layout Keybindings

- `alt+g` — open single-key `layout` picker (`s` split, `m` master_stack, `e` master_right, `t` master_top, `b` master_bottom, `c` centered_master, `k` deck, `3` three_column, `g` grid, `f` monocle, `v` columns, `r` rows, `d` dwindle, `p` bsp)
- `alt+ctrl+g` / `alt+shift+g` — cycle tiling mode forward / backward
- `alt+ctrl+h` / `alt+ctrl+l` — shrink / grow master ratio by `0.05`

## Building

Requires a Rust toolchain matching [rust-toolchain.toml](./rust-toolchain.toml):

```sh
cargo test -p wm-common
cargo test -p wm
cargo build --release
```

Note: Rust (`rustc` / `cargo`) is required to compile and run the test suite.
