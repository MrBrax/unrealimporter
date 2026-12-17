using System;
using System.Collections.Generic;
using Sandbox.UI;

namespace UnrealImporter.Panels;

/// <summary>
/// Small panel builders the importer window is made of.
/// </summary>
internal static class ImporterKit
{
	public static Panel Box( Panel parent, string classes ) => parent.AddChild( new Panel( null, classes ) );

	public static Label Text( Panel parent, string text, string classes = null ) => parent.AddChild( new Label( text ?? "", classes ) );

	public static Label Icon( Panel parent, string icon, string classes = null ) => Text( parent, icon, classes is null ? "icon" : $"icon {classes}" );

	public static Panel Clickable( Panel parent, string classes, Action onClick )
	{
		var panel = Box( parent, classes );
		panel.AddEventListener( "onclick", onClick );
		return panel;
	}

	public static Panel Button( Panel parent, string icon, string text, Action onClick, string classes = "button" )
	{
		var button = Clickable( parent, classes, onClick );
		if ( icon is not null ) Icon( button, icon );
		if ( text is not null ) Text( button, text );
		return button;
	}

	public static Label IconButton( Panel parent, string icon, string tooltip, Action onClick )
	{
		var button = Text( parent, icon, "icon-button" );
		button.Tooltip = tooltip;
		button.AddEventListener( "onclick", onClick );
		return button;
	}

	public static TextEntry Entry( Panel parent, string classes, string text, string placeholder )
	{
		var entry = parent.AddChild( new TextEntry() );
		entry.AddClass( classes );
		entry.Text = text ?? "";
		entry.Placeholder = placeholder;
		return entry;
	}

	/// <summary>
	///  Mutually exclusive options; an option's index is its value. Not generic: hotload can't remap click handlers made
	///  inside a generic type.
	/// </summary>
	public static Panel Segmented( Panel parent, string[] options, Func<int> current, Action<int> select, string[] icons = null, string[] tooltips = null )
		=> parent.AddChild( new SegmentedControl( options, icons, tooltips, current, select ) );

	/// <summary>A labelled on/off switch with an optional line of explanation under it.</summary>
	public static Panel Toggle( Panel parent, string title, string description, Func<bool> current, Action<bool> set )
		=> parent.AddChild( new ToggleRow( title, description, current, set ) );

	/// <summary>Mutually exclusive options as stacked cards, each with an icon and a line saying what it does.</summary>
	public static Panel Choices( Panel parent, (string Icon, string Title, string Description)[] options, Func<int> current, Action<int> select )
		=> parent.AddChild( new ChoiceList( options, current, select ) );

	/// <summary>Reads the current value every tick, so it stays right when the value changes from somewhere else.</summary>
	sealed class SegmentedControl : Panel
	{
		readonly List<Panel> _options = new();
		readonly Func<int> _current;

		public SegmentedControl( string[] options, string[] icons, string[] tooltips, Func<int> current, Action<int> select )
		{
			_current = current;
			AddClass( "segmented" );

			for ( var i = 0; i < options.Length; i++ )
			{
				var index = i;
				var option = Clickable( this, "option", () => select( index ) );
				if ( icons?[i] is { } icon ) Icon( option, icon );
				if ( !string.IsNullOrEmpty( options[i] ) ) Text( option, options[i] );
				if ( tooltips?[i] is { } tooltip ) option.Tooltip = tooltip;
				_options.Add( option );
			}
		}

		public override void Tick()
		{
			base.Tick();

			var current = _current();
			for ( var i = 0; i < _options.Count; i++ )
				_options[i].SetClass( "active", i == current );
		}
	}

	sealed class ToggleRow : Panel
	{
		readonly Func<bool> _current;

		public ToggleRow( string title, string description, Func<bool> current, Action<bool> set )
		{
			_current = current;
			AddClass( "toggle" );
			AddEventListener( "onclick", () => set( !_current() ) );

			var switchPanel = Box( this, "switch" );
			Box( switchPanel, "knob" );

			var stack = Box( this, "stack" );
			Text( stack, title, "toggle-title" );
			if ( !string.IsNullOrEmpty( description ) ) Text( stack, description, "toggle-description" );
		}

		public override void Tick()
		{
			base.Tick();
			SetClass( "on", _current() );
		}
	}

	sealed class ChoiceList : Panel
	{
		readonly List<Panel> _options = new();
		readonly Func<int> _current;

		public ChoiceList( (string Icon, string Title, string Description)[] options, Func<int> current, Action<int> select )
		{
			_current = current;
			AddClass( "choices" );

			for ( var i = 0; i < options.Length; i++ )
			{
				var index = i;
				var option = Clickable( this, "choice", () => select( index ) );
				Icon( option, options[i].Icon );
				var stack = Box( option, "stack" );
				Text( stack, options[i].Title, "choice-title" );
				Text( stack, options[i].Description, "choice-description" );
				_options.Add( option );
			}
		}

		public override void Tick()
		{
			base.Tick();

			var current = _current();
			for ( var i = 0; i < _options.Count; i++ )
				_options[i].SetClass( "active", i == current );
		}
	}

	public static string FormatSize( long bytes )
	{
		if ( bytes >= 1024L * 1024 * 1024 ) return $"{bytes / (1024f * 1024 * 1024):0.##} GB";
		if ( bytes >= 1024 * 1024 ) return $"{bytes / (1024f * 1024):0.#} MB";
		if ( bytes >= 1024 ) return $"{bytes / 1024f:0} KB";
		return $"{bytes} B";
	}

	public static string FormatCount( long n )
	{
		if ( n >= 1_000_000 ) return $"{n / 1_000_000f:0.##}M";
		if ( n >= 1_000 ) return $"{n / 1_000f:0.#}k";
		return $"{n}";
	}

	public static string Plural( int count, string one, string many ) => count == 1 ? $"1 {one}" : $"{count:N0} {many}";
}
