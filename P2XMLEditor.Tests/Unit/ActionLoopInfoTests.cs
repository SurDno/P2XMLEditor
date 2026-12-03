using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.GameData.VirtualMachineElements.InternalTypes;
using P2XMLEditor.Parsing.Element.DemoXElementParsers;
using P2XMLEditor.Parsing.RawData;
using P2XMLEditor.Writing.Element.DemoXElementWriters;
using Xunit;

namespace P2XMLEditor.Tests.Unit;

/// <summary>
/// Demo/Alpha store ActionLoopInfo as one text value: "name&lt;sep&gt;start&lt;sep&gt;end" with
/// &lt;sep&gt; = "NEXT&amp;LOOP&amp;PARAM" on loop lines, and empty/whitespace on the rest.
/// </summary>
[Trait("Category", "Unit")]
public class ActionLoopInfoTests {
	private const string Sep = "NEXT&LOOP&PARAM";

	private static string LineXml(string? loopInfoInnerXml) =>
		"<ActionLine><object id=\"20\">" +
		"<ActionLineType>ACTION_LINE_TYPE_LOOP</ActionLineType>" +
		(loopInfoInnerXml == null ? "" : $"<ActionLoopInfo>{loopInfoInnerXml}</ActionLoopInfo>") +
		"<Name>line</Name><LocalContext>5</LocalContext><OrderIndex>0</OrderIndex>" +
		"</object></ActionLine>";

	private static RawActionLineData LoadSingle(string xml) {
		using var file = new TempFile(xml);
		var raws = new List<RawActionLineData>();
		new DemoXElementActionLineLoader().ProcessFile(file.Path, raws);
		return Assert.Single(raws);
	}

	private static string Escape(string s) => new XText(s).ToString(); // & -> &amp;

	[Fact]
	public void Loader_SplitsNameStartEnd() {
		var raw = LoadSingle(LineXml(Escape($"myList{Sep}const_0{Sep}const_10")));
		Assert.Equal("myList", raw.LoopInfoName);
		Assert.Equal("const_0", raw.LoopInfoStart);
		Assert.Equal("const_10", raw.LoopInfoEnd);
		Assert.False(raw.LoopInfoRandom); // the demo format has no Random flag
	}

	[Fact]
	public void Loader_EmptyParts_AreKeptAsEmptyStrings() {
		var raw = LoadSingle(LineXml(Escape($"{Sep}a{Sep}")));
		Assert.Equal("", raw.LoopInfoName);
		Assert.Equal("a", raw.LoopInfoStart);
		Assert.Equal("", raw.LoopInfoEnd);
	}

	[Fact]
	public void Loader_NameOnly_LeavesStartEndNull() {
		var raw = LoadSingle(LineXml("onlyName"));
		Assert.Equal("onlyName", raw.LoopInfoName);
		Assert.Null(raw.LoopInfoStart);
		Assert.Null(raw.LoopInfoEnd);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData(null)]
	public void Loader_EmptyOrMissing_HasNoLoop(string? inner) {
		var raw = LoadSingle(LineXml(inner));
		Assert.Null(raw.LoopInfoName);
		Assert.Null(raw.LoopInfoStart);
		Assert.Null(raw.LoopInfoEnd);
	}

	// GlobalListName is the one ParameterSource shape whose Write() is the bare string with no VM lookups.
	private static ParameterSource Src(string text) => new() { GlobalListName = text };

	private static ActionLine NewLine(ActionLoopInfo? loop) => new(20) {
		ActionLineType = loop != null ? ActionLineType.Loop : ActionLineType.Common,
		LoopInfo = loop,
		Name = "line",
		LocalContext = new State(5),
		OrderIndex = 0,
	};

	[Fact]
	public void Writer_JoinsSourcesWithSeparator() {
		var line = NewLine(new ActionLoopInfo(Src("myList"), Src("first"), Src("last"), random: false));
		var xml = new DemoXElementActionLineWriter().ToXml(line, new WriterSettings());

		Assert.Equal($"myList{Sep}first{Sep}last", xml.Element("ActionLoopInfo")!.Value);
		// Without carried LineInfo, the loop bounds also fill ActionLineInfo.List.
		Assert.Equal(new[] { "myList", "first", "last" },
			xml.Element("ActionLineInfo.List")!.Elements("value").Select(v => v.Value).ToArray());
	}

	[Fact]
	public void Writer_NoLoop_WritesEmptyValue() {
		var xml = new DemoXElementActionLineWriter().ToXml(NewLine(null), new WriterSettings());
		var loop = xml.Element("ActionLoopInfo");
		Assert.NotNull(loop);
		Assert.Equal("", loop!.Value);
	}

	[Fact]
	public void WriterThenLoader_RoundTrips() {
		var line = NewLine(new ActionLoopInfo(Src("L"), Src("S"), Src("E"), random: false));
		var obj = new DemoXElementActionLineWriter().ToXml(line, new WriterSettings());

		var raw = LoadSingle(new XElement("ActionLine", obj).ToString(SaveOptions.DisableFormatting));

		Assert.Equal("L", raw.LoopInfoName);
		Assert.Equal("S", raw.LoopInfoStart);
		Assert.Equal("E", raw.LoopInfoEnd);
	}
}
