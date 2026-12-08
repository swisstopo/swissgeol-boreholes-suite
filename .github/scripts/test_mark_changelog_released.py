"""Run with: python3 .github/scripts/test_mark_changelog_released.py"""

from mark_changelog_released import mark_released

AT_TAG = """# Changelog

## [Unreleased]

### Added
- Shipped feature.

### Fixed
- Shipped fix.

## v1.0.0 - 2026-01-01

### Added
- Old feature.
"""

ON_MAIN = """# Changelog

## [Unreleased]

### Added
- Shipped feature.

### Changed
- Change merged after the tag.

### Fixed
- Shipped fix.
- Fix merged after the tag.

## v1.0.0 - 2026-01-01

### Added
- Old feature.
"""

EXPECTED = """# Changelog

## [Unreleased]

### Changed
- Change merged after the tag.

### Fixed
- Fix merged after the tag.

## v1.1.0 - 2026-02-01

### Added
- Shipped feature.

### Fixed
- Shipped fix.

## v1.0.0 - 2026-01-01

### Added
- Old feature.
"""

assert mark_released(AT_TAG, ON_MAIN, "## v1.1.0 - 2026-02-01") == EXPECTED
assert mark_released(AT_TAG, AT_TAG, "## v1.1.0 - 2026-02-01").startswith(
    "# Changelog\n\n## [Unreleased]\n\n## v1.1.0 - 2026-02-01\n\n### Added\n"
)
print("ok")
