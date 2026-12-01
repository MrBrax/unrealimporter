using Sandbox;

namespace UnrealImporter.Panels;

/// <summary>
/// The look of the Unreal Importer window: a dark tool pane with a raised settings column and big thumbnail tiles.
/// </summary>
internal static class ImporterStyles
{
	public static readonly Color Background = Color.Parse( "#121317" ).Value;

	public const string Sheet = """
		$chrome: #0b0c0f;
		$bg: #121317;
		$panel: #17191e;
		$raised: #1d2027;
		$hover: #252933;
		$line: #262a33;
		$line-soft: #1e2129;
		$text: #dde1e8;
		$bright: #ffffff;
		$dim: #8a909c;
		$faint: #5c616c;
		$accent: #5aa8ff;
		$accent-dark: #08111d;
		$selected: #1b2a3f;
		$selected-line: #3b6fae;
		$good: #5fc27a;
		$warn: #e8b04a;
		$bad: #e2675e;
		$mesh: #6fb3ff;
		$material: #d690ff;
		$map: #5fc27a;

		.uim-root
		{
			font-family: Inter;
			font-size: 12px;
			color: $text;
			pointer-events: none;
		}

		.uim
		{
			width: 100%;
			height: 100%;
			flex-direction: column;
			background-color: $bg;
			pointer-events: all;
			overflow: hidden;
		}

		.uim .hidden { display: none; }
		.uim .grow { flex-grow: 1; flex-shrink: 1; min-width: 0px; }
		.uim .faint { color: $faint; }

		.uim .icon
		{
			font-family: Material Icons;
			font-size: 16px;
			flex-shrink: 0;
		}

		//
		// Toolbar
		//

		.uim .toolbar
		{
			flex-shrink: 0;
			height: 48px;
			align-items: center;
			gap: 8px;
			padding: 0px 12px;
			background-color: $chrome;
			border-bottom: 1px solid $line;
		}

		.uim .brand
		{
			align-items: center;
			gap: 8px;
			padding-right: 6px;
		}

		.uim .brand .logo { font-size: 20px; color: $accent; }
		.uim .brand .title { font-size: 14px; font-weight: 700; color: $bright; white-space: nowrap; }

		.uim .project-chip
		{
			align-items: center;
			gap: 6px;
			max-width: 420px;
			padding: 6px 10px;
			border-radius: 6px;
			background-color: $panel;
			border: 1px solid $line;
			cursor: pointer;
		}

		.uim .project-chip:hover { background-color: $raised; }
		.uim .project-chip .icon { color: $dim; }

		.uim .project-name
		{
			flex-shrink: 1;
			min-width: 0px;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .search
		{
			width: 300px;
			flex-shrink: 1;
			min-width: 160px;
			align-items: center;
			gap: 6px;
			padding: 0px 8px;
			border-radius: 6px;
			background-color: $bg;
			border: 1px solid $line;
		}

		.uim .search-entry
		{
			flex-grow: 1;
			padding: 6px 0px;
			color: $text;
		}

		.uim .entry
		{
			padding: 6px 8px;
			border-radius: 5px;
			background-color: $bg;
			border: 1px solid $line;
			color: $text;
			align-items: center;
		}

		.uim .entry:focus { border: 1px solid $accent; }
		.uim .entry.number { width: 70px; }

		.uim .segmented
		{
			flex-shrink: 0;
			border-radius: 6px;
			background-color: $bg;
			border: 1px solid $line;
			overflow: hidden;
		}

		.uim .segmented .option
		{
			align-items: center;
			gap: 5px;
			padding: 5px 10px;
			color: $dim;
			cursor: pointer;
			white-space: nowrap;
		}

		.uim .segmented .option .icon { font-size: 14px; }
		.uim .segmented .option:hover { color: $text; background-color: $raised; }
		.uim .segmented .option.active { color: $bright; background-color: $hover; }
		.uim .view-switch .option { padding: 5px 8px; }
		.uim .view-switch .option .icon { font-size: 17px; }

		.uim .field-label
		{
			color: $dim;
			white-space: nowrap;
		}

		.uim .icon-button
		{
			flex-shrink: 0;
			width: 28px;
			height: 28px;
			border-radius: 5px;
			text-align: center;
			align-items: center;
			color: $dim;
			font-family: Material Icons;
			font-size: 17px;
			cursor: pointer;
		}

		.uim .icon-button:hover { background-color: $hover; color: $bright; }

		.uim .button
		{
			flex-shrink: 0;
			align-items: center;
			gap: 6px;
			padding: 6px 12px;
			border-radius: 6px;
			background-color: $raised;
			border: 1px solid $line;
			cursor: pointer;
			white-space: nowrap;
		}

		.uim .button .icon { font-size: 15px; color: $dim; }
		.uim .button:hover { background-color: $hover; color: $bright; }

		.uim .button.primary
		{
			background-color: $accent;
			border: 1px solid $accent;
			color: $accent-dark;
			font-weight: 700;
		}

		.uim .button.primary .icon { color: $accent-dark; }
		.uim .button.primary:hover { background-color: #7cbaff; }

		.uim .button.disabled
		{
			opacity: 0.4;
			cursor: default;
		}

		.uim .button.primary.disabled:hover { background-color: $accent; }

		//
		// Notice bar
		//

		.uim .notice
		{
			flex-shrink: 0;
			flex-direction: column;
			padding: 8px 12px;
			border-bottom: 1px solid $line;
			background-color: $panel;
		}

		.uim .notice-row { align-items: center; gap: 10px; }
		.uim .notice-icon { font-size: 18px; }
		.uim .notice.confirm { background-color: #241f14; color: #e6d3a6; }
		.uim .notice.confirm .notice-icon { color: $warn; }
		.uim .notice.success { background-color: #14231a; color: #bfe3c9; }
		.uim .notice.success .notice-icon { color: $good; }
		.uim .notice.error { background-color: #2a1616; color: #f0c4c0; }
		.uim .notice.error .notice-icon { color: $bad; }

		.uim .notice-details
		{
			flex-direction: column;
			max-height: 160px;
			overflow-y: scroll;
			margin-top: 8px;
			padding: 6px 10px;
			border-radius: 5px;
			background-color: rgba(0, 0, 0, 0.25);
		}

		.uim .notice-detail
		{
			flex-shrink: 0;
			padding: 2px 0px;
			color: $dim;
			font-size: 11px;
		}

		//
		// Columns
		//

		.uim .body
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-height: 0px;
			align-items: stretch;
		}

		.uim .sidebar
		{
			width: 260px;
			flex-shrink: 0;
			flex-direction: column;
			background-color: $panel;
			border-right: 1px solid $line;
		}

		.uim .main
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-width: 0px;
			flex-direction: column;
		}

		.uim .settings
		{
			width: 330px;
			flex-shrink: 0;
			flex-direction: column;
			background-color: $panel;
			border-left: 1px solid $line;
		}

		.uim .column-head
		{
			flex-shrink: 0;
			height: 40px;
			align-items: center;
			gap: 6px;
			padding: 0px 8px 0px 12px;
			border-bottom: 1px solid $line-soft;
		}

		.uim .head-title
		{
			color: $faint;
			font-size: 10px;
			font-weight: 700;
			text-transform: uppercase;
			letter-spacing: 1px;
			white-space: nowrap;
		}

		.uim .head-note
		{
			flex-shrink: 1;
			min-width: 0px;
			padding-left: 6px;
			color: $faint;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		//
		// Folder tree
		//

		.uim .tree
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-height: 0px;
			flex-direction: column;
			overflow-y: scroll;
			padding: 4px 0px;
		}

		.uim .tree-row
		{
			flex-shrink: 0;
			height: 28px;
			align-items: center;
			gap: 4px;
			padding-right: 10px;
			cursor: pointer;
		}

		.uim .tree-row:hover { background-color: $raised; }
		.uim .tree-row.current { background-color: $selected; }
		.uim .tree-row .arrow { width: 18px; color: $faint; text-align: center; }
		.uim .tree-row .arrow:hover { color: $bright; }
		.uim .tree-row .check { width: 20px; color: $faint; text-align: center; }
		.uim .tree-row .check.on { color: $accent; }
		.uim .tree-row .check:hover { color: $bright; }
		.uim .tree-row .folder-icon { color: #d7b45a; }

		.uim .tree-row .name
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-width: 0px;
			padding-left: 2px;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .tree-row .count
		{
			flex-shrink: 0;
			color: $faint;
			font-family: Roboto Mono;
			font-size: 10px;
		}

		//
		// Content
		//

		.uim .content-head { gap: 4px; }

		.uim .breadcrumb
		{
			flex-shrink: 1;
			min-width: 0px;
			align-items: center;
			overflow: hidden;
		}

		.uim .crumb
		{
			flex-shrink: 1;
			min-width: 28px;
			padding: 3px 6px;
			border-radius: 4px;
			color: $dim;
			white-space: nowrap;
			overflow: hidden;
			cursor: pointer;
		}

		.uim .crumb .label
		{
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .crumb:hover { background-color: $hover; color: $bright; }
		.uim .crumb.current { color: $bright; font-weight: 600; flex-shrink: 0; }
		.uim .crumb-separator { color: $faint; font-size: 14px; }

		.uim .content-head .toggle, .uim .content-head .field-label { flex-shrink: 0; }
		.uim .content-head .breadcrumb { flex-shrink: 1; min-width: 60px; }
		.uim .content-head .head-note { flex-shrink: 1; min-width: 0px; }
		.uim .content-head .toggle { padding: 4px 6px; align-items: center; }
		.uim .content-head .toggle .stack { flex-shrink: 0; }
		.uim .crumb-separator { flex-shrink: 0; }
		.uim .content-head .toggle-title { color: $dim; }

		.uim .content
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-height: 0px;
			flex-direction: column;
		}

		.uim .content.is-empty .cells { display: none; }

		.uim .cells
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-height: 0px;
			width: 100%;
		}

		.uim .cells.large, .uim .cells.medium, .uim .cells.tiles
		{
			padding: 12px;
			gap: 10px;
		}

		.uim .cell > .asset
		{
			width: 100%;
			height: 100%;
		}

		.uim .empty
		{
			flex-grow: 1;
			flex-direction: column;
			align-items: center;
			justify-content: center;
			gap: 8px;
			padding: 40px;
		}

		.uim .empty-icon { font-size: 56px; color: $faint; margin-bottom: 6px; }
		.uim .empty-title { font-size: 16px; font-weight: 700; color: $bright; }
		.uim .empty-text { color: $dim; margin-bottom: 8px; }

		//
		// Tiles: large and medium icons
		//

		.uim .asset
		{
			cursor: pointer;
			border-radius: 8px;
			border: 1px solid transparent;
		}

		.uim .asset:hover { background-color: $raised; }
		.uim .asset.selected { background-color: $selected; border: 1px solid $selected-line; }
		.uim .asset.partial { border: 1px solid $line; }

		.uim .asset.large, .uim .asset.medium
		{
			flex-direction: column;
			padding: 6px;
			gap: 6px;
		}

		.uim .thumb
		{
			flex-shrink: 0;
			position: relative;
			align-items: center;
			justify-content: center;
			border-radius: 6px;
			background-color: $panel;
			background-size: contain;
			background-position: center;
			background-repeat: no-repeat;
		}

		.uim .asset.large .thumb, .uim .asset.medium .thumb { flex-grow: 1; flex-shrink: 1; min-height: 0px; }
		.uim .asset.large .info, .uim .asset.medium .info { flex-shrink: 0; }

		.uim .thumb .placeholder { color: $faint; font-size: 48px; }
		.uim .asset.medium .thumb .placeholder { font-size: 36px; }
		.uim .asset.tiles .thumb .placeholder { font-size: 28px; }
		.uim .asset.details .thumb .placeholder { font-size: 14px; }
		.uim .thumb.has-image .placeholder { display: none; }
		.uim .asset.folder .thumb .placeholder { color: #d7b45a; }

		.uim .thumb .check
		{
			position: absolute;
			top: 4px;
			left: 4px;
			font-size: 20px;
			color: $dim;
			border-radius: 4px;
			background-color: rgba(11, 12, 15, 0.7);
		}

		.uim .asset.selected .check, .uim .asset.partial .check { color: $accent; }
		.uim .thumb .check:hover { color: $bright; }
		.uim .asset.map .check { display: none; }

		.uim .thumb .badge
		{
			position: absolute;
			top: 4px;
			right: 4px;
			padding: 3px;
			font-size: 13px;
			border-radius: 4px;
			background-color: rgba(11, 12, 15, 0.7);
		}

		.uim .nanite-chip
		{
			flex-shrink: 0;
			padding: 1px 5px;
			border-radius: 3px;
			font-size: 10px;
			font-weight: 700;
			color: #f0c879;
			background-color: rgba(58, 46, 22, 0.85);
		}

		.uim .thumb .nanite-chip { position: absolute; bottom: 4px; left: 4px; }
		.uim .asset.medium .thumb .nanite-chip { display: none; }
		.uim .asset.details .nanite-chip { margin-right: 4px; }

		.uim .asset.mesh .badge { color: $mesh; }
		.uim .asset.material .badge { color: $material; }
		.uim .asset.map .badge { color: $map; }
		.uim .asset.medium .badge { display: none; }

		.uim .info
		{
			flex-direction: column;
			min-width: 0px;
			gap: 2px;
			padding: 0px 2px;
		}

		.uim .info .name
		{
			color: $text;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .asset.large .info .name { font-weight: 600; }
		.uim .asset.selected .info .name { color: $bright; }

		.uim .info .meta, .uim .info .folder-path
		{
			color: $faint;
			font-size: 11px;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .asset.medium .info { align-items: center; }
		.uim .asset.medium .info .name { font-size: 11px; max-width: 100%; }
		.uim .asset.medium .info .meta { display: none; }

		//
		// Tiles: thumbnail beside the details
		//

		.uim .asset.tiles
		{
			align-items: center;
			gap: 10px;
			padding: 6px;
		}

		.uim .asset.tiles .thumb { width: 70px; height: 70px; }
		.uim .asset.tiles .thumb .check { font-size: 16px; top: 2px; left: 2px; }
		.uim .asset.tiles .thumb .badge { display: none; }
		.uim .asset.tiles .info { flex-grow: 1; flex-shrink: 1; }
		.uim .asset.tiles .info .name { font-weight: 600; }

		//
		// Details list
		//

		.uim .details-header
		{
			flex-shrink: 0;
			height: 28px;
			align-items: center;
			gap: 8px;
			padding: 0px 12px 0px 10px;
			border-bottom: 1px solid $line-soft;
			color: $faint;
			font-size: 11px;
			font-weight: 600;
		}

		.uim .details-header > *
		{
			align-items: center;
			gap: 2px;
			cursor: pointer;
		}

		.uim .details-header > *:hover { color: $text; }
		.uim .details-header .check-space { width: 52px; cursor: default; }
		.uim .sort-arrow { font-size: 12px; }

		.uim .asset.details
		{
			align-items: center;
			gap: 8px;
			padding: 0px 12px 0px 10px;
			border-radius: 0px;
			border: 0px;
			border-bottom: 1px solid $line-soft;
		}

		.uim .asset.details.selected { border: 0px; border-bottom: 1px solid $line-soft; }
		.uim .asset.details .check { width: 20px; color: $faint; font-size: 17px; }
		.uim .asset.details.selected .check, .uim .asset.details.partial .check { color: $accent; }
		.uim .asset.details .thumb { width: 24px; height: 24px; border-radius: 3px; }

		.uim .asset.details .name, .uim .details-header .name
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-width: 0px;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .column { flex-shrink: 0; white-space: nowrap; overflow: hidden; }
		.uim .asset.details .column { color: $dim; }
		.uim .column.kind { width: 90px; }
		.uim .column.number { width: 80px; justify-content: flex-end; text-align: right; }
		.uim .column.number.wide { width: 270px; }
		.uim .column.folder { width: 190px; text-overflow: ellipsis; }
		.uim .asset.details .column.folder { color: $faint; }

		//
		// Settings
		//

		.uim .settings-list
		{
			flex-grow: 1;
			flex-shrink: 1;
			min-height: 0px;
			flex-direction: column;
			overflow-y: scroll;
			padding-bottom: 12px;
		}

		.uim .section
		{
			flex-shrink: 0;
			flex-direction: column;
			gap: 8px;
			padding: 12px 14px 14px 14px;
			border-bottom: 1px solid $line-soft;
		}

		.uim .section-head
		{
			align-items: center;
			gap: 8px;
			color: $bright;
			font-weight: 700;
		}

		.uim .section-head .icon { color: $accent; }

		.uim .section .segmented { align-self: flex-start; }
		.uim .shown-when { flex-direction: column; gap: 8px; }

		.uim .hint
		{
			color: $faint;
			font-size: 11px;
		}

		.uim .path-row { align-items: center; gap: 8px; }

		.uim .path
		{
			padding: 6px 8px;
			border-radius: 5px;
			background-color: $bg;
			border: 1px solid $line;
			color: $dim;
			font-size: 11px;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .inline-field { align-items: center; gap: 8px; }

		.uim .choices { flex-direction: column; gap: 4px; }

		.uim .choice
		{
			gap: 10px;
			padding: 7px 10px;
			border-radius: 6px;
			border: 1px solid $line-soft;
			cursor: pointer;
		}

		.uim .choice:hover { background-color: $raised; }
		.uim .choice.active { background-color: $selected; border: 1px solid $selected-line; }
		.uim .choice .icon { color: $dim; padding-top: 1px; }
		.uim .choice.active .icon { color: $accent; }
		.uim .choice .stack { flex-direction: column; flex-shrink: 1; min-width: 0px; gap: 1px; }
		.uim .choice-title { font-weight: 600; }
		.uim .choice.active .choice-title { color: $bright; }
		.uim .choice-description { color: $faint; font-size: 11px; }

		.uim .toggle
		{
			gap: 10px;
			align-items: flex-start;
			border-radius: 6px;
			cursor: pointer;
		}

		.uim .section .toggle { padding: 4px 0px; }
		.uim .toggle .stack { flex-direction: column; flex-shrink: 1; min-width: 0px; gap: 2px; }
		.uim .toggle-title { white-space: nowrap; }
		.uim .toggle:hover .toggle-title { color: $bright; }
		.uim .toggle-description { color: $faint; font-size: 11px; }

		.uim .switch
		{
			flex-shrink: 0;
			width: 30px;
			height: 16px;
			margin-top: 1px;
			border-radius: 8px;
			background-color: $hover;
			border: 1px solid $line;
		}

		.uim .switch .knob
		{
			width: 10px;
			height: 10px;
			margin: 2px;
			border-radius: 5px;
			background-color: $dim;
		}

		.uim .toggle.on .switch { background-color: $accent; border: 1px solid $accent; justify-content: flex-end; }
		.uim .toggle.on .switch .knob { background-color: $accent-dark; }

		//
		// Footer
		//

		.uim .footer
		{
			flex-shrink: 0;
			height: 52px;
			align-items: center;
			gap: 10px;
			padding: 0px 12px;
			background-color: $chrome;
			border-top: 1px solid $line;
		}

		.uim .status
		{
			color: $dim;
			white-space: nowrap;
			overflow: hidden;
			text-overflow: ellipsis;
		}

		.uim .selection-summary { color: $text; white-space: nowrap; }

		.uim .progress
		{
			flex-shrink: 0;
			width: 180px;
			height: 6px;
			border-radius: 3px;
			background-color: $raised;
			overflow: hidden;
		}

		.uim .progress .fill
		{
			height: 100%;
			width: 0%;
			background-color: $accent;
		}

		.uim .button.import { padding: 8px 16px; }
		""";
}
