# Changelog

## [Unreleased]

### Added
- A borehole can be moved to another workgroup in the General tab of the borehole, when editing. The list offers the workgroups in which the user holds the role the borehole's workflow status needs: at least Editor for a draft, at least Reviewer for a borehole in review. The move keeps the workflow status and the checkmarks of all tabs except General, removes the "changes requested" flag, and keeps the assignee only if they hold that role in the new workgroup. Moving boreholes with the bulk edit follows the same rules, and the move is rejected if the user lacks that role in the new workgroup for any selected borehole.
- The overview map has a legend that explains the borehole symbols. It switches between the themes drilling purpose, borehole type, restriction, workflow status, borehole length and available contents, and the map draws the symbols of the chosen theme. Available contents shows whether a borehole has profiles, documents or photos, one at a time. The theme, the chosen contents and whether the legend is collapsed are kept in the URL and when returning from a borehole. A button in the legend briefly highlights all boreholes on the map. In the anonymous view instance, the legend shows drilling purpose, borehole type, borehole length and available contents.

### Changed
- Dataextraction service was updated to v1.2.2.
- Dataextraction service was updated to v1.2.2-rc.
- The overview map no longer colours the boreholes by restriction by default; it shows the drilling purpose, with new symbols.
- The borehole table on the overview is only as high as its rows, up to half the window, so the map gets the remaining space.
- Hovering a borehole on the overview map, or its row in the table, outlines its symbol in purple. A popover lists the boreholes under the pointer, or those of a hovered cluster, with their symbol, name and value in the active legend theme. Clicking a single borehole opens it; clicking overlapping boreholes keeps the popover open, outlines them in pink and lists them as links. Escape, a click on the map or zooming out closes it.
- Boreholes at exactly the same location are drawn on the overview map as one badge with their number. Hovering the badge lists them, clicking it keeps the list open. A badge also takes in the boreholes and badges it touches at the current zoom, so none are hidden under it; such a badge zooms in on click, like a cluster. Clusters are drawn in the same style; a cluster of a single borehole shows the borehole's symbol and opens the borehole on click.
- The overview shows loading indicators on the map, in the table and instead of "Boreholes: 0" while the boreholes load, and says so when they could not be loaded. It loads the filter statistics only while the filter panel is open. It keeps loaded results for five minutes, so switching browser tabs, returning from a borehole or paging back no longer downloads them again. Changes made in the same browser tab show at once, changes from other tabs or other users within five minutes.
- Messages shown at the top of the page no longer close when clicking elsewhere. They close with their close button or after a few seconds, so a double-click can no longer hide a message right after it appears.
- The polygon filter is kept in the URL like all other filters, so it survives a page reload and can be shared as a link. Polygons are drawn by clicking; freehand drawing with the Shift key is no longer available. A polygon reaching outside the map area is not applied; a message asks to draw it again and the previous polygon stays. Double-clicking the map no longer zooms in, so a polygon can be finished with a double-click.
- The borehole filter API (`POST /api/v2/borehole/filter`, `/filter/stats` and `/suggest`) no longer accepts `ids`. `polygon` takes LV95 (EPSG:2056) coordinates; a geometry that is not a polygon or lies outside Switzerland is rejected with 400 Bad Request.
- Paging and sorting the borehole table in the overview no longer reload the map.
- The URL of the overview follows the map while panning and zooming, so a shared link opens the same map section. A link to the overview shows only what it contains; filters, table settings and map section from earlier visits in the same browser tab are restored only when returning to the overview from a borehole or the settings.
- Number fields accept a comma as the decimal separator and turn it into a point. The depth filters in the overview show thousands separators like the borehole form.
- Selected options in the overview's filter panel all look the same: a highlighted outline, as the yes and no options already had. Selected options of the other filters, such as workflow status or restriction, were filled before.
- The borehole filter API (`POST /api/v2/borehole/filter`) no longer returns `geoJson`. The map features of the filtered boreholes come from the new `POST /api/v2/borehole/filter/map`, which takes the same filter criteria without paging and ordering.
- When zooming in on the overview map, the clusters give way to the individual boreholes two zoom levels earlier.
- The borehole API (`GET /api/v2/borehole/{id}`) no longer returns the borehole's child data (stratigraphies, completions, sections, observations, attachments, log runs, borehole geometry and the workflow history). It returns a new `availability` object that tells which kinds of child data exist; each kind is still available from its own endpoint. `PUT /api/v2/borehole` answers 204 No Content instead of returning the borehole.
- The name, original name, project name and ID code filters in the overview match whole words instead of any part of a value: `B1` finds `B1/2` and `KB B1` but no longer `B12` or `GB12`, and `12` no longer finds `12345`. A change between letter and digit also ends a word, so `KB` finds `KB12`. All four filters suggest values while typing, the ID code included, with the best matches first and the number of boreholes each returns. Bookmarked filter links may return fewer boreholes. These filters take at most 200 characters: the overview accepts no longer input, and the borehole filter API, suggestions included, rejects longer values with 400 Bad Request.
- The filter chips of the ID code, depth and restriction date filters in the overview name their attribute, for example `Borehole length > 1'250` or `ID code: 1`, instead of showing only the value. Depths show thousands separators and dates the format 31.12.2024. A filter chip cut off by the width of the filter panel shows its full text on hover.

### Fixed
- The lithology tab shows layers with a negative depth (above the reference point) when not editing. Before, the depth scale started at 0 m and hid them.
- Boreholes get the municipality they lie in today. Before, they got the municipality as of 1850, for example "Madretsch" instead of "Biel/Bienne". To correct existing boreholes, run the maintenance task "Migrate Locations" with "only missing" switched off after the update.
- Removing a filter while a polygon filter is active shows all boreholes in the polygon again instead of keeping the removed filter's restriction. The counts in the filter panel and the search suggestions now also take the polygon into account.
- Boreholes with many lithology layers no longer make the detail page slow. Starting and stopping editing, saving a form and changing the workflow status no longer reload all of the borehole's data.
- The description field in the lithological description modal and the facies description modal is now higher.
- Extracting a stratigraphy again from the same profile now also shows the first page of the first extracted stratigraphy in the preview. Before, the preview stayed on the first page of the profile until the application was reloaded.
- A failed stratigraphy extraction is no longer started again on its own when returning to the browser tab or when the network connection comes back. Extracting again is up to the user.
- Reloading the overview keeps the map section, the filters and the table page as they were shown. Before, a reload could show a map section from an earlier visit that no longer matched the active filters, or an earlier table page.
- The depth filters in the overview only accept numbers, so typing a letter no longer replaces the overview with an error page.
- Filter values in a link or from the previous visit that the filter panel cannot produce, such as an impossible date, an unknown workflow status or a list of more than 100 entries, are ignored instead of showing an error page.
- A date typed into the restriction filter of the overview is applied whatever its year. Before, a year up to 1800 was ignored without notice while the field kept showing it.
- With the PDF view open, the history in the status tab of a borehole narrows to make room, and the review and approval tables scroll sideways when the space left is too narrow. Before, the left part with the workflow status and its buttons was cut off and could not be scrolled to.
- Icons next to long text keep their size. Before, the delete icon of a long filter chip in the overview shrank to a tiny cross.
- The log run dialog shows only a cancel button when the borehole is not being edited. Before, it also showed an apply button that had nothing to apply.
- Clicking into a read-only number field, such as the depths of a log run when the borehole is not being edited, no longer marks it as required although it shows a value.
- Sorting photos by depth in the attachments table now orders them by depth value instead of alphabetically.
- Saving changes to the "Public" setting of photos sends them once. Before, they were sent twice, and an error on the first attempt was not shown.

## v2.2.115 - 2026-11-16

### Changed
- The overview loads faster on slow connections. API responses are now compressed and no longer indented, which cuts the data downloaded for the map and the table to about 7 percent of its previous size.
- The CSV export of boreholes is no longer limited to 100 boreholes. The JSON exports (JSON and JSON + profile) are now limited to 500 boreholes instead of 100.

### Removed
- The unused borehole attribute `IsPublic` is removed from the database, the API and the CSV and JSON exports. Files that still contain it can be imported as before; the value is ignored.
- The unused `isDefault` attribute of codelist entries is removed from the database and the API.

## v2.2.107 - 2026-11-11

### Added
- Lithological layer descriptions can be analyzed automatically. The lithology dialog offers an "Analyze" action that fills the structured fields from the description text, highlights every field it changed, lists the changes in a table, and lets them be undone field by field or all at once, including a switch between Lockergestein and Festgestein. It needs a data extraction service that offers the classification endpoint and runs with `BERT_ENABLED=true`, which the Helm chart now sets.
- Boreholes have two new attributes in the restriction section of the General tab: "Stored in the drill core repository" (yes, no or not specified) and "Source document type" (any of driller's log, borehole profile, report, plan, other, not specified). New and existing boreholes start at "no". Both attributes can be filtered, bulk edited, copied, imported and exported. The CSV columns are `CoreRepositoryStored` and `SourceTypeIds`, the latter as comma separated codelist ids.
- The grain size of a lithology description can now also be set to the ranges fine-medium, fine-coarse and medium-coarse.

### Changed
- Dataextraction service was updated to v1.2.0.
- The borehole filter endpoint no longer returns `filteredBoreholeIds` and needs fewer database queries. Boreholes with equal sort values are now paged in a stable order, so no borehole is skipped or repeated between pages.
- Several users can be added to a workgroup, or a user to several workgroups, in one step. The dialog lists them with checkboxes and a "Select all" option and gives all of them the chosen role.
- A user now has exactly one role per workgroup. Assigning a role to a user who already has one in that workgroup replaces it. Users who had several roles in a workgroup keep only the highest one, so their permissions stay the same.
- The Validator role is removed because it granted no permissions beyond Reviewer. Users who were Validators are now Reviewers.
- The workgroup roles View and Controller are renamed to Reader and Reviewer, so the roles are now Reader, Editor, Reviewer and Publisher. The role names stored in the database change accordingly to READER, EDITOR, REVIEWER and PUBLISHER.
- Setting workgroup roles through the API with an unknown role now returns 400 Bad Request, and with a user or workgroup that does not exist 404 Not Found, instead of a server error.
- The role of a user in a workgroup is now shown as a dropdown in the user and workgroup administration and can be changed there directly.
- The dialogs for adding users to a workgroup and workgroups to a user no longer offer users or workgroups that already have a role there. Their role is changed in the table instead.

### Fixed
- Extracting a stratigraphy from a newly uploaded scanned profile now waits until text recognition (OCR) of the profile has finished and shows a note while it runs. Before, the extraction started right away and found no stratigraphy. If text recognition failed, the dialog says so instead of extracting and explains how to repeat it. Closing the dialog also discards the result, so selecting the profile again extracts anew.
- When extracting a stratigraphy takes longer than the maximum waiting time, the dialog now says so and suggests trying again later or entering the stratigraphy manually, instead of reporting a general error.
- Text extraction from a newly uploaded scanned profile in the labeling panel now waits until text recognition (OCR) has finished. Until then, and when it failed, the text extraction button explains why instead of reporting that no text was recognized.
- When a stratigraphy is extracted from a profile with several pages, the preview now jumps to the first page of the first extracted stratigraphy as soon as the extraction has finished.
- Inactive users and disabled workgroups are no longer offered when adding users to a workgroup or workgroups to a user.
- The workflow now judges each possible assignee by their role in the borehole's workgroup instead of their highest role in any workgroup.
- Editors, Reviewers and Publishers of a workgroup can open the status of its boreholes in every status. Actions they are not allowed to take in the current status are locked. After requesting a review, editors stay on the status page instead of being sent back to the location.
- The "Publish" button is greyed out for users who are not Publishers in the borehole's workgroup.
- Returning from a borehole to the overview no longer occasionally jumps the table back to an earlier page or the default sorting when the borehole was opened right after paging or sorting.
- In the lithology dialog, the "entry required" errors on the unconsolidated rock soil type and secondary component dropdowns now disappear as soon as the later component that required them is cleared, and no longer leave the fields marked red after they are filled again.
- In edit mode, the checkbox in the header of the "Public" column of the attachment and LOG file tables now follows the rows. It could appear checked although no row was public, for example after adding the first photo to a borehole.
- When saving a LOG run fails, the message now says which run or file it is about and is shown in the user's language, also when a file upload fails for a technical reason or a run number is already taken.
- The entries in the workflow history now display the correct date.

## v2.2.57 - 2026-10-08

### Added
- The overlay shown while saving LOG runs now names the file being uploaded, its position in the save, and how much of it has been transferred.
- The export overlay now shows how much of the export has been downloaded.
- Uploads and exports can be cancelled by clicking the overlay or its cancel button. A cancelled export stops the download and the work it triggers on the server; a cancelled upload keeps the files that already reached the server, and the remaining changes stay unsaved so the save can be repeated.
- Both CSV files of the LOG import are now optional, so LOG files can be imported for LOG runs that already exist. At least one of the two files is still required.

### Removed
- The terms of service editor in the settings. The disclaimer shown on first visit now always uses the texts shipped with the application, and the stored terms and acceptance records are deleted from the database.

### Changed
- The disclaimer is now shown per user instead of per browser, so everyone sharing a workstation is asked to accept it, and it reappears whenever the texts change.
- Upgraded to .NET 10.
- Upgraded the AWS SDK used for the S3 file storage to version 4.
- LOG files are uploaded in chunks, so an upload is no longer cut off after a minute and is retried rather than restarted when a chunk fails.
- The export dialog closes as soon as a format is chosen, and the transfer is reported by an overlay over the page instead of over the dialog.
- The stratigraphy extraction now distinguishes between an extraction that completed without finding a stratigraphy and one that failed. A failed extraction reports the error and offers to try again. While an extraction takes unusually long, a note asks you to keep waiting.
- The LOG import can be stepped through in both directions. Going back keeps the files already selected, and the report can be left to adjust the selection and import again once the attachment uploads have finished or been cancelled.
- Importing LOG runs and LOG files no longer fails as a whole when some rows have a problem. Every row that is complete and valid is imported, and a report shows what was added, what already existed, what was skipped because information is still missing, and what needs to be corrected. Running the same import again adds only what is newly complete, without creating duplicates.

### Fixed
- The borehole overview no longer fails to load in Safari. The page previously showed an error message instead of the borehole table.
- The error message shown when the overview page cannot be loaded is now translated instead of displaying an internal placeholder text.
- Fixed out of memory failures when the data extraction service processes large documents.
- Exporting LOG runs with large attachments no longer fails. LOG file exports and downloads are streamed instead of being assembled in memory, so files larger than 2 GB can now be exported and downloaded up to the 5 GB limit.
- LOG runs are now always displayed on VIEW, even without any files or without public files.
- Exporting boreholes with attachments, exporting photos, and downloading photos and profiles are now streamed instead of being assembled in memory. The download starts as soon as the first bytes are ready.
- Opening a profile in the side panel on a VIEW instance behind a password prompt no longer asks for the password again and again without accepting it.
- Uploading a LOG file under a name the LOG run already holds now says so, instead of reporting an unexpected error.
- Uploading a large LOG file no longer fails after 60 seconds.
- Accented characters such as é, è and à are no longer garbled when exporting boreholes, codelists or LOG data to CSV, or when importing CSV files. Exported CSV files now begin with a UTF-8 byte order mark so that Excel opens them with the correct character set, and imported CSV files are accepted both as UTF-8 and in the ANSI (Windows-1252) encoding that Excel produces with "Save As -> CSV".
- The labeling panel now shows an error when a profile page cannot be loaded, instead of staying empty.
- Extern-sync no longer stops syncing when a synced borehole was moved to another workgroup in the target database. Boreholes that already exist in any workgroup of the target database are skipped again.

## v2.1.1748 - 2026-07-28

### Changed
- Upgraded to PostgreSQL 18 and PostGIS 3.6.

## v2.1.1739 - 2026-07-10

### Fixed
- Headers on the Lithostratigraphy and Chronostratigraphy panels now update correctly.

## v2.1.1736 - 2026-07-08

### Added
- Scalable and panable lithology view including lens column.
- Updated `chronostratigraphy` and `lithostratigraphy` table headers and moved add-layer button to the bottom of the table.

### Changed
- Unified the column header styling of the chronostratigraphy and lithostratigraphy tabs with the lithology tab and collapsed the hierarchy title bar into the same row as the column labels so the header is thinner; the visibility toggle for each hierarchy level (eon, era, …) now sits inside its column and a hidden column collapses to a small eye icon in place.
- Removed the lithology thumbnail column from the chronostratigraphy and lithostratigraphy tabs; depth scale is now the leftmost data column. The add-layer button moved from the header to a dashed "+" button at the bottom of the table, matching the lithology tab's add affordance.
- Migrated the user map overlay settings from the legacy v1 API to the v2 API.
- Migrated borehole bulk editing and bulk deletion from the legacy v1 API to the v2 API, and re-enabled bulk editing of purpose, status and lithology, lithostratigraphy and chronostratigraphy of the top bedrock.
- Removed the legacy Python (v1) API entirely; all endpoints now run on the .NET v2 API.

### Fixed
- Extern-sync no longer creates duplicate boreholes in the target database when a borehole's coordinates were recalculated; the duplicate check now compares the LV03 coordinates correctly.
- The lithology tab now opens showing the full borehole depth, matching the chronostratigraphy and lithostratigraphy tabs, instead of zooming in on the first layer.
- Borehole name was not saved when immediately navigating back to the overview.
- Fixed borehole name changes being lost when returning to the overview directly after saving. 

## v2.1.1703 - 2026-06-25

### Added
- Added new codelist entry `VSP` to `log_tool_type` schema.
- The OCR status for attached files is now displayed in the attachments table.
- Functionality to edit lithological descriptions from the lithology modal.
  
### Changed
- Deleted unused Swiss coordinate reference systems.
- Gaps in the lithological and facies description columns are now displayed as neutral cells per depth row instead of a merged warning block.
- Unified database column names for users, stratigraphy and codelist.
- BREAKING: codelist CSV export columns renamed
- Reference Codelist instead of enum for OriginalReferenceSystem in borehole.
- Lithology rock type can now be left unspecified (in addition to unconsolidated and consolidated). Stratigraphy extraction creates lithologies as unspecified by default.
- Redesigned lithology table to edit depths in the table overview and stratigraphy extraction.
- Typescript types for backend models are now generated from swagger doc.
- The lithology tab and stratigraphy header are now saved together in a single request, and stratigraphy extraction creates stratigraphies with their lithology contents in one operation.
- The read-only lithology view now uses the same table layout as the edit view, with a per-cell copy button that copies the cell's text to the clipboard.
- Migrated the terms and conditions endpoints from the legacy API to the v2 API.
- Set stratigraphy name as required and fill in default name for currently empty fields.
- The current user is now loaded from the v2 API (`/api/v2/user/self`) instead of the legacy v1 API.

### Fixed
- Fixed bug where casing name was not correctly displayed in the select on the backfill card.
- Long descriptions in the stratigraphy lithology table now wrap to a new line instead of widening the cell.
- Navigating to inexistent borehole detail view by URL now shows a not found message instead of throwing an error.
- Prevent navigate to previously deleted stratigraphy.

## v2.1.1631 - 2026-05-13

### Added
- Added identifier filters.
- Import functionality for LOG.
- Borehole name and sub route are now displayed in the document title.
- Show a loading mask in the save bar while saving to prevent edits and navigation during the save.

### Changed
- Filters are now organized in new sections. Filters for attachments, LOG and municipalities were added.
- When the main map is fitted to the extent of the (filtered) boreholes, a padding is applied to the extent.
- Filter UI was redesigned and now supports multiple selections and chips per selected filter value.
- Upgraded swissgeol OCR service to version 1.1.4.
- Upgraded swissgeol Data Extraction service to version 1.0.162.
- The database tables `boreholeFiles` and  `files` were merged into one table `profiles`.
- Creating an empty stratigraphy now opens a modal that prompts for the name; the stratigraphy is created on confirmation and the user is taken straight to it.
- Exported LOG attachments are now grouped in folders by run number instead of being prefixed with a UUID. Duplicate file names per log run are prevented on upload and import.
- LOG import dialog now assigns attachments per run number instead of as a flat list.
- Normalize inconsistent casing in `codelist` text values for "other" / "not specified" across all four language columns.
- Unified database column names for borehole, terms_accepted, terms, users_roles, roles, workgroups and config.
- API authentication now uses OIDC access tokens instead of id tokens.

### Fixed
- Only one workgroup could be added at once. Only with a complete refresh of the page another workgroup could be added.
- The FormDialog could not be closed when the form was in an invalid state. Cancel and Apply buttons now replace the single Close button.
- Additional identifiers are now ordered alphabetically by ID type on save.
- Fixed bug where the same identifier type could be added multiple times to a borehole.
- When saving fails on the identifiers panel due to missing required fields, the form now scrolls to the first error.
- Original name was not hidden in the borehole filter when opened in view mode.

## v2.1.1568 - 2026-04-23

### Added
- Export functionality for LOG.

### Changed
- Duplicate boreholes (matching coordinates and total depth within the same workgroup or within the imported file) can now be imported.
- Translations for borehole identifier codelist entries were streamlined.
- Extracting multiple stratigraphies from a single PDF document is now supported.
- Additional borehole identifiers are now administered on a separate detail page.
- Optional comments to additional identifiers can now be added.
- The cluster layer on the map is now displayed at higher zoom levels still.
- Openlayers was upgraded to version 10.9.0.
- The borehole name section and restriction sections were moved from the location page to the general tab of the borehole detail view.
- The consent banner choice is now remembered for a year, so users no longer have to accept the terms again on every visit.

### Fixed
- Boreholes could be edited after being published.

## v2.1.1530 - 2026-04-02

### Added
- Added major version Docker image tag (e.g. `:v2`) to the release workflow.
- Added maintenance tasks admin page with background job infrastructure for location and coordinate migrations, persistent execution log, and auto-polling UI.
- Added a new maintenance task to merge duplicate users sharing the same email address by reassigning all data from obsolete accounts to the newest user.
- Added additional lithostratigraphy codes.

### Changed
- Multiple id values for a `boreholeId`/`identifier type` pair are now supported.
- Borehole identifiers `IDKernlager` and `IDGeoDin` are no longer supported.
- Deleted legacy stratigraphy and layer code, and renamed stratigraphyV2 to stratigraphy.
- Deleted unused translations.
- Migrated `custom.lithostratigraphy_top_bedrock` codelist to `lithostratigraphy`.
- Migrated `custom.chronostratigraphy_top_bedrock` codelist to `chronostratigraphy`.
- Deleted legacy codelists `colour`, `alteration`, `description_quality` and `custom.lithology_top_bedrock` (migrated to `lithology_con`).
- Restriction until now has the data type `DateOnly` instead of `DateTime`.
- Added pod and container security context hardening across all Helm charts (seccomp profiles, privilege escalation prevention, capability dropping, read-only root filesystems).
- Changed client Dockerfile to use numeric UID instead of named user for Kubernetes `runAsNonRoot` compatibility.

### Fixed
- All tables in the `logs` and `attachments` tab of the borehole detail view were missing pagination.
- Fixed Chronostratigraphy and Lithostratigraphy tabs not being correctly greyed out when empty.
- Included all missing properties from `Lithology`/`LithologyDescription` in borehole JSON import.
- Application would freeze when borehole imports failed.
- Fixed bug where there was no appropriate overflow when selecting files in the sidepanel.
- Fixed display conflicts in sidepanel and stratigraphy extraction view.
- Fixed bug where non-admin users could not copy boreholes. Hierarchical user roles are now applied to the copy-borehole functionality.
- Copy facies and lithological descriptions when copying a stratigraphy.
- Fixed display of facies when not editing a borehole.
- Fixed bug where the top bedrock intersected default value could not be overwritten.
- Reset form when switching between unconsolidated and consolidated rock in lithology.

## v2.1.1462 - 2026-02-19

### Added
- Added new GitHub Action workflow to add a release-candidate Docker image tag to a specific version.

### Changed
- Upgraded dataextraction service to version 1.0.144
- Migrated *swissgeol-boreholes* Helm chart repository to this GitHub repository.

### Fixed
- Fixed French translation of codelist entry `casing plugging`.
- Included all missing properties from `Lithology`/`LithologyDescription` in borehole JSON export.
- The default height reference system was not added when creating a new borehole.
- Fixed repeated Basic Auth password prompts.

## v2.1.1431 - 2026-01-29

### Changed
- Upgraded NuGet packages and GitHub actions.
- Upgraded swissgeol OCR service to version 1.1.3.

## v2.1.1427 - 2025-11-27

### Fixed
- Lithologies used deprecated `custom.lithology_top_bedrock` codelists instead of the new `lithology_con`.

## v2.1.1425 - 2025-11-20

### Changed
- The max file size for file uploads in the log tab has been increased to 5 GB.

## v2.1.1422 - 2025-11-13

### Fixed
- The casing was not displayed in the form select element when editing a sealing.

## v2.1.1419 - 2025-11-13

### Added
- Added new lithology UI and backend to manage the borehole's lithologies. Removed legacy lithology UI.
- Added functionality to automatically extract lithological descriptions from borehole profiles.
- Added new log UI and backend to add, edit and delete borehole log runs and log files.

### Changed
- Update legal links in disclaimer for all languages.
- Upgraded to PostgreSQL 17 and PostGIS 3.5.

## v2.1.1358 - 2025-09-24

### Changed
- Use new codelists for stratigraphy properties in borehole.
- Renamed codelist schema `texture_mata` to `texture_meta`.

## v2.1.1346 - 2025-09-23

### Changed
- Migrated stratigraphies and layers to new lithology tables.

## v2.1.1335 - 2025-09-17

### Added
- Added new lithology table

## v2.1.1328 - 2025-09-11

### Changed
- Filters for registration are now hidden on the view instance.
- The _show all_ switch in the filters is now hidden on the view instance and all fields are shown by default.

### Fixed
- _view-sync_ did not sync *Water ingresses*, *Groundwater measurements* and *Field measurements* correctly.

## v2.1.1325 - 2025-09-08

### Changed
- Upgraded swissgeol OCR service to version 1.1.0.
- Added new workflow UI and backend to manage the borehole's publication status. Removed legacy workflow UI and backend.
- Filters for workgroup and status are now hidden on the view instance.
- Attachments can now be exported without editor privileges.
- _view-sync_ now also syncs published public attachments.
- Adding or importing boreholes is now explicitly disabled when no workgroup is selected.
- Moved geometry format names to localization files to support translations.
- _extern-sync_ now syncs all boreholes once they reach the `Reviewed` status.

### Fixed
- Boreholes that were locked by any user could not be edited by others, including administrators, even after lock timeout expiration.
- There was an overflow issue in UI of the borehole detail view in the tabs _borehole_ and _completion_.

## v2.1.1266 - 2025-07-22

### Changed
- Upgraded to Node 22.

## v2.1.1257 - 2025-07-17

### Changed
- Lithology, lithostratigraphy and chronostratigraphy are combined into one menu item.
- Removed description quality of lithological descriptions and facies descriptions.

### Fixed
- The pagination was not displayed on the last page of the borehole table.
- Borehole exports no longer contain photos.
- Fixed bug where public checkbox state was reset when adding a new attachment (e.g. photo, profile, document) to a borehole.
- The axis labels on top view geometry chart were switched and the ticks did not include any decimals.
- Adjusted table style to match the UI-design.

## v2.1.1230 - 2025-06-13

### Added
- Added the documents tab to the borehole attachments.

### Changed
- Updated _extern-sync_ logic to filter published boreholes by target workgroup for duplication check.
- In the overview map when hovering over a borehole, clicking the tooltip text now navigates to the borehole detail view. If several boreholes are located at the same position, a list of boreholes is displayed in the tooltip and clicking on one of them navigates to the respective borehole detail view.
- Administrators can now edit workgroup names on the settings page.
- Show loading indicator when importing data.
- Select input fields now filter and display only the options that match the user's input.
- Remove type from profile table.

### Fixed
- Boreholes could not be exported in the _view_ environment.
- `Boreholes.swissgeol.ch ID` was not listed in the location type ID filter.
- The lithostratigraphy was missing when copying a stratigraphy.
- Loading a page by url did not work after a redirect from the login page.
- When changing settings for lithology fields, the state of the checkboxes would be lost when navigating away and returning.
- Editing boreholes with photos would cause an error.
- Boreholes with observations could not be exported as JSON.

## v2.1.1200 - 2025-05-22

### Added
- Added the photos tab to the borehole attachments.
- Added photo viewer to the borehole sidepanel.
- Added data collection to detail page.
- Automatic conversion from meters above sea level (MASL) to measured depth (MD) in hydro module.

### Changed
- Upgraded to React 19.1
- Refactored save logic in the borehole detail view.
- Refactored attachments tabs to unify the design and behavior of the tables.
- Pagination in the side panel now navigates to first and last page of the document, instead of the next or previous file when clicking on the outer arrows.
- Added codelist entry 'liner' to the codelist `casing_type`.

### Fixed
- Boreholes were always copied to the default workgroup instead of the selected workgroup.
- _view-sync_ failed if the source database had a default workgroup named `Default`.
- Depths with thousand separators could not be input in lithostratigraphy and chronostratigraphy.
- Fixed a bug where copy boreholes dialog could not always be closed.
- Fixed French translation of codelist entry `grab drilling`.

## v2.1.1162 - 2025-04-10

### Fixed
- Calculations of TVD resulted in an error when the distance between the two coordinates to interpolate was larger than their difference of MD.

## v2.1.1156 - 2025-04-04

### Added
- Added a button to add workgroups in the workgroup administration.

### Changed
- The text extraction button is now disabled when the text extraction is in progress.
- Update legal links in disclaimer for all languages.
- Number inputs in the borehole sections, hydrogeology, completion and layer descriptions are now displayed with thousand separators.
- The borehole geometry charts and tables now display numbers with thousand separators.
- Bump data extraction API version to v1.0.30.
- The panel displaying the PDF is now also visible when editing is disabled.
- Inputs in filters and the lithology form and the lithology layer form now have the new UI style.
- Reduced data of exported JSON files.

### Fixed
- When extracting coordinates from a PDF with the labeling feature, they could not be reset by pressing the discard changes button.
- Copying a borehole did not update its casing references to the copied casings.
- Importing a borehole with attachments assigned to a non-existent user id resulted in an error.
- When exporting .zip archives for boreholes whose names contained dots the .zip extension was missing.

## v2.1.1125 - 2025-03-19

### Changed
- Attachments are now displayed in a table following new UI design.

### Fixed
- Attachments page was missing scrollbars.
- The input field for the alternate name was always overwritten by the original name when loading the location page.
- Tooltips in the labeling area where not complete and would sometimes overlap with text to be selected.
- Copy borehole to the correct workgroup if the user only has edit permissions in a single workgroup.
- Very small numbers were not displayed correctly in hydrogeology result tables.

## v2.1.1116 - 2025-03-17

### Changed

- Increased Disclaimer dialog width.

## v2.1.1113 - 2025-03-17

### Added

- Added a table displaying all the users in the admin settings.
- Added a detail view for users in the admin settings.
- Added a table displaying all the workgroups in the admin settings.
- Added a detail view for workgroups in the admin settings.
- Enable auto setting of depth in MASL in hydro module.
- Added functionality to copy extracted text to clipboard in the labeling panel.
- New _extern-sync_ Docker image for syncing published boreholes from a source to a target database.
- Added highlighting of words that will be included in text extraction.
- Added data collection with consent option.

### Changed

- The settings are now displayed in tabs.
- A spinner is now displayed during the file download when exporting data.
- In the data extraction panel the boxes can now be drawn with click and drag instead of two clicks.
- Detail page side navigation items are greyed out if there is no applicable content.
- Content tabs of completion and borehole sections are greyed out if there is no applicable content.
- The pressure unit in the hydrotest module is now displayed as `kPa` instead of `Pa`.
- The values in the hydrotest results are now displayed with thousand separators.

### Fixed

- When hovering over the main side navigation icons, an incorrect background color was displayed for the hovered icon.
- Before export or import check if the user has the correct role and is in the same workgroup as the borehole.
- Fix sorting by drilling purpose in borehole table.
- Fix unexpected reset of column width in borehole table.
- Stop automatic update of alternate name when it is different from the original name.

## v2.1.1052 - 2025-02-04

### Added

- Added functionality to import borehole attachments inside a ZIP file.
- Added field `Top bedrock intersected` to borehole form.

### Changed 

- Exporting boreholes as CSV and JSON (without attachments) is now also available in anonymous mode. 
- Display an error message to the user when attachment files could not be fetched from cloud storage during export.
- Removed all asterisks from required form fields.
- Updated the UI design of the tabs component.
- Reincluded download link for codelist references in the import panel.
- Formfield border color now depend on whether borehole editing is enabled or not.
- Select dropdown arrows are now only displayed if borehole editing is enabled.
- Add thousand separators to large numbers in borehole overview table.

### Fixed

- Workgroup reset in the bulk edit form had to be clicked twice to take effect. 
- Numeric inputs on the borehole tab were not correctly reset.
- When navigating away from the sections tab with unsaved changes, no warning prompt was displayed.
- Replace whitespaces in borehole attachments before upload. Also replace whitespaces in existing filenames.
- When importing boreholes or creating a new borehole the workgroup could not be selected.
- Scrollbar not appearing in the borehole general tab when the screen height was smaller than the tab height.

## v2.1.1025 - 2025-01-17

### Added

- Added ZIP export with JSON and attachments for single and multiple boreholes.
- Added geopackage export for single and multiple boreholes.

### Changed 
- Removed attachments from csv import.
- Updated recommended csv headers for borehole import to camel case e.g. `OriginalName` (snake case e.g. `original_name` is still supported for all properties except for custom identifiers).
- Changed order of `Top Bedrock (fresh)` and `Top Bedrock (weathered)` fields in borehole form.
- When importing custom IDs with CSV, the headers are now dynamically mapped to the `borehole_identifier` codelists in the database.
- Moved borehole import to side drawer and adapted UI design.
- Years greater than 9999 can no longer be used in date inputs.
- The application language is now determined by the browser language if it is any of the supported languages.
- Changed the icon for opening the labeling area.
- Removed import id from csv import.

### Fixed

- Observations were not included in exported borehole JSON file.
- Fixed bug where values of 0 were not displayed in numeric input fields.
- Fixed bug where `Lithostratigraphhy Top Bedrock` and `Chronostratigraphhy Top Bedrock` were not displayed in form after updating them and navigating away.
- Ensure all hydrotest codelist values are imported.
- JSON export/import did not handle borehole geometry and location geometry correctly.
- JSON import did not handle casing references of observations, backfills and instrumentations correctly.
- In some cases, the color of the workflow badge did not match the publication status.

## v2.1.993 - 2024-12-13

### Added

- WMTS Services are now supported as custom user layers.
- Added data extraction API.
- Added support to extract coordinates from a borehole attachment.
- Show ChangedAt and ChangedBy information in borehole detail header.
- Add JSON and CSV export for single and multiple boreholes.
- The workgroup name is now displayed in the borehole location tab.
- Added new API endpoint to retrieve all boreholes.
- Add JSON import for boreholes.

### Changed

- Updated the style of bulk edit form.
- Hide the `help` button in the navigation bar in read-only mode.
- Hide the `original_name` field in the borehole detail view in read-only mode.
- Updated the style of the location tab.
- Changes on the location tab and the borehole tab are now saved by clicking the `Save` button, instead of immediately.
- The `alternate_name` is now displayed in the borehole detail header and the map markers.
- From depth and to depth are no longer displayed in groundwater level measurements.
- Updated the layout of the borehole general tab.
- Removed deduplication check when adding and detaching attachments.
- When copying a borehole, attachments won't be copied.
- Removed csv lithology import.

### Fixed

- _view-sync_ did not clean up unpublished boreholes.
- User permissions were not checked when detaching files from boreholes.
- The basemap selector buttons were not displayed correctly on hover.
- No scrollbar was displayed in the side drawer when many additional layers were added.
- There was no appropriate error message when the drawn box did not contain extractable coordinates.
- There was an internal error alert when navigating back from the borehole detail to the borehole table in anonymous mode.
- The responsive design of the coordinate segment in the detail view was broken.
- When clicking the select all checkbox in the borehole table, only the boreholes on the current page were selected.
- Some filter chips were missing translations or where not displayed correctly.
- Filtering striae for `not specified` returned wrong results.
- Filtering by `borehole status` did not work.
- When saving with ctrl+s in the borehole sections, the form content was reset.
- When copying a borehole, the nested collections of observations were not copied.
- There was a bug when changing the order, transparency or visibility of custom WMS user layers.
- The borehole status was not translated everywhere in the workflow panel.

## v2.1.870 - 2024-09-27

### Added

- Tooltips to main side navigation.
- Location hash for tabs in borehole detail view.
- Language dropdown in the header.
- Added health check endpoint for the .NET API.
- Added possibility to run the boreholes web application in read-only mode.
- New _view-sync_ Docker image for syncing free/published boreholes from a source to a target database.

### Changed

- Renamed technical attributes `kind_id_cli` to `borehole_type_id`, `top_bedrock` to `top_bedrock_fresh` and `qt_top_bedrock` to `top_bedrock_weathered`.
- Moved groundwater radio buttons in borehole form to the bottom.
- Made `startTime` and `reliability` optional for hydrogeology.
- Removed title from prompt dialog.
- Use standard prompt dialog for deleting boreholes.
- Updated standard alert.
- Updated styling of attachment upload button.
- It is now possible to restart a workflow from every publication status.
- Renamed codelist entries for casing type and casing material.
- Upgraded to PostgreSQL 15 and PostGIS 3.4.
- Removed unused `IsViewer` flag from user.
- Removed unused `UserEvent` from user.
- Migrated `User` API endpoints to .NET API.
- Disclaimer is now displayed at every login.
- Changed boreholes table design.
- Migrated `Workgroup` API endpoints to .NET API.
- Use `filled` style for form components.
- The borehole table now displays the attribute `alternate_name` instead of `origianal_name` in the `Name` column.
- Removed `supplier_wgp` column from `workgroup` table.
- Fixed typo in `consistency` codelist.
- Updated the style of various buttons.
- Map zoom level and center are now preserved when returning to the main map.
- Deactivated the possibility to select page size in borehole table pagination.

### Fixed

- Attribute `top_bedrock_weathered` could not be imported.
- Badge with number of active filters on sidebar did not include polygon filter.
- Fixed label for water ingress menu item.
- Location precision filter caused an internal error.
- Base maps were loaded beyond their maximum zoom level.
- `layer_depth_to` was displayed in filter even though it was not selected in the filter settings.
- Users can now only import or add new boreholes to workgroups where they have an editor role.
- Label for description quality was wrong in lithology filter and settings.
- Boreholes could not be deleted in the detail view if the publication status was not `Change in progess`.
- Boreholes table loaded all boreholes instead of none when a filter combination with polygon was used that did not return any boreholes.
- Boreholes table reset scroll position when hovering over a row.
- When returning to the boreholes table from another page, the last scroll position was lost.
- Status filter labels were not displayed correctly.
- Order of groundwater level measurement attributes was incorrect.
- The `Name` attribute in the borehole form was not correctly updated when first navigating to the page.
- Fixed german translation for `clay pellets` and french translation for `openBorehole`.

## v2.1.772 - 2024-06-27

### Added

- Added borehole geometry panel.
- Added secondary header to borehole detail view.
- Added new codelist entries for `casing_type` and `backfill_material`.
- Added new basemap selector in maps.

### Changed

- Added `outcrop` to codelist `borehole_type`.
- Made boreholes table on the map page collapsible.
- Changed sidebar layout and design.
- Moved form to add a borehole from modal to sidepanel.
- Removed fields `Inclination` `InclinationDirection` and `QtInclinationDirectionId` from borehole.
- Removed filter by map functionality.
- Moved icon to handle custom layers to sidebar.
- Show more entries on the boreholes table when screensize is smaller than 1200px.
- Calculate TVD values in General panel using the geometry of the borehole.
- Moved logout to header and improved header style.
- Removed entries `drilling_date`,`drilling_diameter`,`drilling_method_id`,`spud_date` and `cuttings_id` from the borehole import.
- Removed entries `inclination`,`inclination_direction` and `qt_inclination_direction_id` from the borehole import.
- Removed settings for `codelist translations` and `identifiers` from admin settings.
- Removed entries `total_depth_tvd`, and `qt_total_depth_tvd_id` from the borehole import.
- Renewed lithology codelists in schema `custom.lithology_top_bedrock`.
- Moved publication status in detail view to separate tab.
- Published boreholes cannot be edited anymore.

### Fixed

- Fixed precisions where not correctly displayed for imported coordinates.
- When editing lithology layers, the view would always scroll to the bottom of the layer stack when finished.
- Added missing foreign key constraints on `borehole_files` composite primary keys.

## v2.0.687 - 2024-04-19

### Added

- Added borehole sections panel.

### Changed

- Disabled viewer mode, moved map settings from viewer settings to editor settings.
- Renamed codelist `custom.qt_top_bedrock` to `depth_precision`.
- Placed `casing_elements` inputs on two lines for better readability.
- Sorted common.json files alphabetically and removed unused entries.
- Removed `public` field in publication workflow.
- Removed developer debug functionality.
- Removed unneeded scroller component.
- Remove fields from borehole that are now part of sections.
- Renamed `spud_date` to `drilling_start_date`.
- Adapted map icons to match common style of swissgeol applications.
- New casing element's top depths is set to the previous casing element's bottom depth by default.
- Set minimal resolution to 0.1 for open layer maps.
- Renamed table `borehole_codelist ` to `borehole_identifiers_codelist`.
- Changed order of menu items in borehole detail view.
- Split generic join table `hydrotest_codelists` into 3 separate join tables for each many to many relationship between hydrotest and codelist.

### Fixed

- Fixed direct navigation to nested urls.
- Fixed hash routing for completion tabs.
- When copying a borehole `completions`, `hydrogeological observations` and `borehole sections` were not copied.
- Updated favicon for help.
- Fixed zoom level when loading detail map.
- Fixed authorization exception for users who have not yet been assigned to a role or workgroup.

## v2.0.644 - 2024-03-22

### Added

- Reusable form components.
- Quality attribute for stratigraphy.
- Support Amazon Cognito logout flow.
- IsOpenBorehole option for instrumentation and backfill.
- Support adding multiple field measurement results in `hydrogeology`.
- Show prompt for unsaved changes when switching data card or completion tabs.
- Add entry `resin` to codelist `backfill_material` and entries `U-probe` and `double U-probe` to codelist `casing_type`.
- Show prompt before deleting data card.

### Changed

- Updated layer management to use the .NET API.
- Update stratigraphy management to use the .NET API.
- Hide outer ring for disabled radio buttons.
- Handle Authentication with a OpenID Connect.
- Improved input behavior for various input fields. E.g. stratigraphy name.
- Increased editing lock timeout to 60 minutes.
- Administrators are always allowed to edit all boreholes.
- Removed the functionality to add new users since they are now managed by the IAM.
- Removed the functionality to edit user details (first name, surname and password) since they are now managed by the IAM.
- Removed middle name from user details because it was not used until now.
- Disable inputs of the editor view's _borehole_ tab, when editing mode is not active or borehole status does not allow editing.
- Simplified and restructured the completion section (database, API, UI).
- Link hydrogeology observations to new completion casing.
- Use always _m MD_ as unit for borehole depth.
- Use reusable form components for hydrogeology.
- Replaced label for layer description quality.
- Reduced number of seeded boreholes for development from 10'000 to 3'000.
- Use reusable card components for hydrogeology.
- Renamed various codelists to have more evocative names (e.g. `location_precision` instead of `qt_location`, `plasticity` instead of `mlpr101`, …)
- Remove stratigraphy kind.
- Split generic join table `layer_codelists` into 6 separate join tables for each many to many relationship between layer and codelist.
- Replaced create-react-app (react-scripts) with vite for frontend tooling.
- Included typescript configuration.
- Prevent typing dates in profile and filter, only allow selecting date in datepicker.
- Split table `casing` into tables `casing` and `casing_element`.
- Store precision of coordinates, to be able to display zeros after the decimal points in coordinate inputs.
- Link casing to backfill.
- Removed square brackets from _m MD_ in `chronostratigraphy` and `lithostratigraphy`.
- Implemented a validation to check the user's role and the lock status of the borehole before performing any data manipulations on child tables in the .NET API.
- Include completion in casing name for hydrogeological observations.
- Removed property _isLast_ from `ChronostratigraphyLayer`, `LithostratigraphyLayer`, `LithologicalDescription` and `FaciesDescription`.
- Removed feedback functionality.
- Included new `swissgeol boreholes` logo and icon.
- Removed `completed` checkbox from hydrogeology observations and added option `open hole` to completion name.
- Removed the configurable welcome message on the login overlay.
- Login is performed automatically on page visit.
- Use a non-root user to run the boreholes web application.

### Fixed

- Ensure hydrogeology components are loaded properly when refreshed.
- Fix translations for _new_ buttons.
- Fixed delete behavior for non-nullable foreign keys of type _Codelist_.
- Fixed height reference system display.
- Fixed hydrotest kind display.

## v2.0.506 - 2023-12-21

### Added

- Table and controller for completion.

### Changed

- Use numeric input instead of dropdown for top bedrock quality fields.
- Proxy requests to legacy api through .NET API with authentication.
- Disable inputs of the editor view's borehole _location_ tab, when editing mode is not active or borehole status does not allow editing.
- Remove obsolete database view `completness`.
- Use a non-root user in the .NET Docker image.

## v2.0.476 - 2023-12-08

### Changed

- Upgraded to OpenLayers 8.
- Upgraded to .NET 8.
- Upgraded to Node 20.

## v2.0.452 - 2023-07-05

### Added

- Added new field `national_interest` to borehole table.
- Added support for _ID boreholes.swissgeol.ch_ as a filter ID type.
- Added filter for chronostratigraphy.
- Added filter for lithostratigraphy.

### Changed

- Removed `lithostratigraphy_id` from import.
- Renamed stratigraphy filter to lithology filter.

### Fixed

- Fixed bug where value for debris lithology was not displayed.

## v2.0.441 - 2023-06-12

### Added

- Added new symbols for borehole types 'virtual borehole' and 'other'.
- Panel to edit lithostratigraphy layers.

### Changed

- Updated the lithostratigraphy codelist table.
- Upgraded to OpenLayers 7.
- Removed lithostratigraphy and chronostratigraphy from lithology.
- Removed obsolete columns `facies_description_lay` and `lithological_description_lay` from layer table.

### Fixed

- Fixed bug where empty strings were displayed instead of _unknown_ in the _casing_ dropdown when adding water ingresses, hydrotests, groundwater measurements or field measurements.
- Fixed label and setting for lithology top bedrock attribute of layer.
- Fixed bug where normal user had no permission to create hydrotests.

## v2.0.422 - 2023-06-02

### Added

- Lithology csv import.
- Table and controller for lithostratigraphy.

### Changed

- The hydrotest input mask now supports selecting multiple hydrotest kinds.
- Enable all file types as borehole attachments.
- Improved appearance of import UI.
- Increased maximum of displayed validation errors during borehole import to 1000.
- Hide overlapping chronostratigraphy layer depth labels and add depth scale.

### Fixed

- Fixed italian translation for _completionFinished_.
- Workgroup dropdown in the import menu was not scrollable.
- Ensure duplicated boreholes are detected during borehole import.
- When the application was set to German, an issue occurred where the term 'keine_Angabe' was unecessarily displayed in the lithology subtitle.
- Ensure copied stratigraphy is not primary.
- Ensure borehole attachments can be managed by any user role.
- Enable upload of borehole attachments with a size of up to 200 Mb.
- Show message when borehole import takes longer than 30 seconds.
- Chronostratigraphy fields were not translated.
- Lithology layers not sorted by depth in viewer.

## v2.0.400 - 2023-05-24

### Added

- Added link to online help in import dialog.
- Upload borehole attachments using borehole import feature.
- Added boreholes.swissgeol.ch id to details view.
- Added `import_id` as required field for borehole import.
- Added functionality to add, edit and delete hydrotests, which belong to the hydrogeology observations of a borehole.
- Added functionality to add, edit and delete field measurement, which belong to the hydrogeology observations of a borehole.
- Added csv export for current codelist table.
- Added the fields _qt_location_, _qt_elevation_, _reference_elevation_qt_ and _reference_elevation_type_ to bulk editing.
- Use .NET API for managing borehole files.

### Changed

- Changed style of the inputs when editing _lithological_descriptions_ and _facies_descriptions_ to _outlined_.
- Borehole duplicates are only identified within the same workgroup when importing boreholes.
- Filter contents are shown directly below the filter group without reordering.
- Harmonized labels for _from_depth_ and _to_depth_ fields across the application.
- The duplicate checks for a borehole's _original_name_ and _alternate_name_ have been removed. Duplicate names are now allowed.
- Improve chronostratigraphy edit, change the stratigraphy selection to a simple dropdown.

### Fixed

- Fixed and extended chronostratigraphy geolcodes.
- Fixed login with passwords containing `:` and other non ASCII characters.
- Fixed label of _completion_finished_ in hydrogeological observations, which used to be always in german.
- The chronostratigraphy edit panel shows progress indicator when no stratigraphies or lithologies exist.
- Copy and delete buttons not visible when editing lithology.
- Show stratigraphy with empty name as unknown.

## v2.0.298 - 2023-04-18

### Added

- Defined borehole csv import fields `original_name`, `location_x` and `location_y` as required.
- Added validation for required borehole csv import fields.
- Added online help.
- Added validation for duplicated boreholes during the cvs import.
- Added functionality to add, edit and delete wateringresses, which belong to the hydrogeology observations of a borehole.
- Added option to edit workgroup in bulk edit dialog.

### Changed

- Changed all db attributes of type _date_ to _timestamp with timezone_.
- Support `ID Kernlager` (_drill core storage facility ID_) in csv import.
- Removed _clone_ and _delete_ icons in chronostratigraphy header.
- Made csv import validation error modal content scrollable.
- Replaced csv import validation messages with more specific messages.
- Updated csv borehole upload endpoint to additionally handle list of PDF's.

### Fixed

- Fixed scrolling behaviour for _lithological_descriptions_ and _facies_descriptions_.
- Fixed missing datapoints on map zoom after filtering by map extent.
- Fixed table was reset to page 1 when returning to borehole list from detail with appearance _Map & List|Details_ and _List|Details & Map_.
- Fixed search filters were not applied to points on map.
- Fixed scrolling behaviour for _lithology_layers_.
- Fixed error when repeatedly sorting by "original name" that caused the application to crash under special circumstances.

## v2.0.273 - 2023-04-04

### Added

- Added functionality to edit facies description seperately from lithology.
- Added functionality to scroll to newly created lithology layer.
- Added separate panel to edit chronostratigraphy layers.
- Added minimal csv-import for boreholes.

### Changed

- Memorized table and map state when navigating through the application.
- When leaving settings page, correctly navigate back to the previously selected mode (viewer or editor).
- Display loader icon when fetching data for stratigraphy or users.
- Removed _lithological description_ and _facies description_ from lithology layer in viewer mode, editor mode and in settings.
- Removed _set manually_ from resolving options when deleting a lithology layer.
- Display lithology layer details in lithology column in editor mode.
- Immediately delete layers in _casing_ and _backfill_ columns, without showing a delete dialog.
- Removed export functionality.
- Removed blue info button of displayed maps in map settings.
- Updated Chronostratigraphy Codelist entries.
- Made Lithology a sub-menu of Stratigraphy.
- Display chronostratigraphy colors in chronostratigraphy editor.
- Migrated chronostratigraphy _Middle Jurassic undifferenciated_ to _Middle Jurassic_.
- Removed height reference system column from editor view list.
- Removed import settings from administrator settings.
- Enabled editor mode settings for all user types.
- Replaced csv import coordinates related columns by `location_x` and `location_y`.
- Auto detect the provided coordinate reference system in the csv import and calculate the coordinates for the not provided reference system.

### Fixed

- Creating, editing or deleting lithological descriptions was not allowed for non-admin users.
- When creating and locating a new borehole, each click added a new point on the map.
- Added missing translations when editing a locked borehole, giving feedback or deleting an ID type.
- Fixed internal error when adding a backfill with _no casing_.
- Fixed internal error in viewer/editor settings for _Stratigraphy fields_ when clicking _Select all_.
- Fixed error when downloading a borehole profile.
- Fixed bug where a facies description with a height of 0 could be created.
- Fixed broken layout of _lithological description_ and _facies description_ columns when a gap of more than one layer was created in the _lithology_ column.
- Fixed bug where lithological descriptions where not copied when copying boreholes or stratigraphies.
- Fixed bug where coordinates were not updated when pasted in the coordinate input.
- Empty text or numeric fields are always displayed as `-` in the detail sections of the viewer mode.
- Enabled translation of transparency label in map settings.
- Removed unnecessary Italian text in publish confirmation modal.
- Added status submit message in all languages.
- Allowed uploading the same file for different boreholes.
- Display an error message if a file is already uploaded for a particular borehole.
- Resolved error when selecting `Instrumentation` with no EDIT role and no stratigraphy defined for borehole.
- Fixed and improve flaky Instrumentation tests.
- Improved rendering of Instrumentations.
- Removed unnecessary borehole property `date` from csv import as well as in the database.

## v2.0.186 - 2023-02-13

### Added

- Added new location migration endpoint in order to be able to manually update location information (country_bho, canton_bho and municipality_bho).

## v2.0.183 - 2023-02-10

### Added

- Added functionality to edit lithological description seperately from lithology.

### Changed

- Replaced all generic browser alerts with styled alerts.

### Fixed

- Fixed bug where selecting the location filter as viewer or editor caused the application to crash.
- When copying a borehole, layer properties with multiple values (i.e. USCS3) were ignored and not copied.
- Copying a borehole was not allowed as non-admin user.

## v2.0.169 - 2023-02-07

### Added

- Added new data migration endpoint to recalculate the coordinates depending on whether the original spatial reference system is LV03 or LV95 based.

### Changed

- Get Municipality, Canton, Country from geo.admin.ch service. Removed obsolete Canton / Municipality tables.
- Removed unnecessary units from various labels.
- Reused styles in map component.
- Removed unnecessary JSON attributes when loading borehole geometries.
- Placed `original_lithology` field after `lithology` in viewer/editor settings for _Stratigraphy fields_.
- Empty text or numeric fields are always displayed as `-` in the detail sections of the viewer mode.
- Added workgroup filter to viewer.
- Removed unused table `bdms.geodin_files` from database.
- Use REST API v2 to display layer in viewer mode.

### Fixed

- Fixed partly unresponsive UI by avoiding unnecessary data loading on startup.
- Fixed bug where setting or changing the borehole location on the map in editor mode caused the application to freeze.
- Disabled possibility to draw and move point in detail map when borehole is not locked.
- When copying a stratigraphy, layer properties with multiple values (i.e. USCS3) were ignored and not copied.

## v2.0.133 - 2023-01-19

### Added

- Added db constraints for table `layer_codelist`.
- Display original_lithology field in viewer and editor mode.

## v2.0.131 - 2023-01-16

### Added

- Added possibility to add a casing layer (_CasingId_) to an instrument.
- Added new columns in borehole table for LV03 coordinates.
- Added inputs for entering coordinates in LV03 as well as LV95. The coordinates in the coordinate system that were not entered by the user, are automatically transformed and completed.
- Added search filter for reference systems (LV03 and LV95).
- Added cluster layer for displaying points on map while maintaining application performance.
- Added input field to codelist translation UI, that is used to change the order of the codelist.
- Added filter in editor mode for registration details creation date and user.
- Added db constraints for `stratigraphy.fill_casng_id_sty_fk` and `layer.gradation_id_cli`.
- Added new db field `original_lithology` to layer table. The new field contains english text values of `unconrocks_id_cli` and `lithok_id_cli`.

### Changed

- Migrated existing LV95 coordinates into LV03 coordinates using 'shift' method. Preserve original LV95 coordinates for some selected boreholes (e.g. Bülach-1-1, ...).
- Points on the overview map are now displayed as clusters depending on zoom level.
- Ordered codelists in translation UI by `order` column instead of by `geolcode`.
- Coordinates, elevations diameters and depths in inputs and texts are now displayed with thousand separators.
- Removed `mentions` functionality in workflow comments.
- Removed unused columns from database: `borehole.import_id`, `borehole.tecto_id_cli`, `stratigraphy.import_id`, `layer.import_id`, `layer.tectonic_unit_id_cli`, `layer.symbol_id_cli`, `layer.soil_state_id_cli`, `layer.kirost_id_cli`.
- Removed unused table `bdms.statigraphy_codelist` from database.
- Removed `layer.unconrocks_id_cli` and `layer.lithok_id_cli` from database.
- Changed cardinality of `uscs3` field on `bdms.layer` to m:n.

### Fixed

- Fixed sending feedback e-mail.
- Display `lithology_top_bedrock`, `lithostratigraphy_top_bedrock`and `chronostratigraphy_top_bedrock` as domain trees in bulk edit.
- Added space above the instrument list.
- Fixed bug where casing IDs could be selected, even though the name of completion was `No casing`.
- Fixed bug where filtering by `identifier` led to bugs in bulk edit.
- Fixed bug where points with spatial reference system LV03 were not correctly displayed on detail map.
- Fixed bug where groundwater radio buttons were not displayed.
- Correctly display number of boreholes, independently of map appearance.
- Disabled possibility to draw and move point in detail map when borehole is not locked.
- Fixed layout of comments in publication workflow.
- Immediately update tickboxes in admin user role UI.
- Display dropdown with values from schema `qt_top_bedrock` for attribute `qt_depth` to streamline all qt drowpdowns
- Display _Filter by map_ in Editor when appearance is _Large Map_.
- Fixed bug where clicks on clusters or points have been ignored on viewer map.
- Fixed bug where updating of `qt_depth` led to error.

## v2.0.65 - 2022-11-04

### Added

- Added this changelog.
- Added new .NET REST API (_v2_).
- Added new API endpoint (_/v2/version_).
- Added stable Docker image tags for testing environment.
- Added UI for updating translations of codelists in editor settings.
- Added fake data for development.
- Added version/environment information in feedback e-mail.
- Added version number in web client.
- Added functionality to add instruments without casing.
- Added a new about page in settings containing license information.
- Added automatic release notes for newly created GitHub releases.

### Changed

- Updated _Dokumentation_ page in settings.
- Standardized messages for empty profiles, empty casing and missing stratigraphy.
- Updated the app title in the top left to show the new _boreholes.swissgeol.ch_ name including the correct environment.
- Removed _Enter as viewer_ login option.

### Fixed

- Added missing option _Keine Angabe_ for layer_striae.
- Fixed blank screen in viewer mode.
- Added missing package to fix Docker health check in production.
- Fixed broken total_depth attribute reference in table.
- Improved stratigraphy viewer.
- Fixed terms of service.
- Always show up to date login screen text.
- Fixed filter dropdowns not updating.
- Fixed appearance setting label.
- Fixed error highlight of identifier fields.
- Fixed bulk edit.
- Fixed sorting in borehole tables in viewer and editor mode.
- Fixed text displayed in backfill tab, when no backfill is available.
- Fixed text displayed in instrument tab, when no instrument is available.
- Fixed dialog message when enabling user.
- Fixed creation of user with admin role.
- Added missing translations when publishing new welcome messages.
- Fixed copying of boreholes.
- Added missing checks for contributions when deleting users.
- Removed obsolete `borehole.contact_id` column.
- Always displays `Show all` button when editing instruments.
