using System;
using P2XMLEditor.Data;
using P2XMLEditor.GameData.VirtualMachineElements;
using P2XMLEditor.GameData.VirtualMachineElements.Enums;
using P2XMLEditor.Parsing.Helpers;
using P2XMLEditor.Writing.Element.DemoXElementWriters;
using P2XMLEditor.Writing.Element.ReleaseXElementWriters;
using Xunit;

namespace P2XMLEditor.Tests.Unit;

/// <summary>EventTime is "days:hours:minutes:seconds" with no zero padding, in every format.</summary>
[Trait("Category", "Unit")]
public class EventTimeTests {
	[Theory]
	[InlineData("0:0:0:0", 0, 0, 0, 0)]
	[InlineData("1:7:30:0", 1, 7, 30, 0)]
	[InlineData("12:23:59:59", 12, 23, 59, 59)]
	[InlineData("0:07:05:09", 0, 7, 5, 9)] // padded input still parses
	public void Parse_ReadsFourFields(string text, int d, int h, int m, int s) {
		Assert.Equal(new TimeSpan(d, h, m, s), XElementExtensions.ParseTimeSpanString(text));
	}

	[Theory]
	[InlineData("")]
	[InlineData("7:30:00")]       // TimeSpan-style, three fields
	[InlineData("1:2:3:4:5")]
	public void Parse_WrongFieldCount_IsZero(string text) {
		Assert.Equal(TimeSpan.Zero, XElementExtensions.ParseTimeSpanString(text));
	}

	private static Event NewEvent(TimeSpan time) => new(30) {
		EventTime = time,
		EventRaisingType = EventRaisingType.Time,
		Name = "evt",
		Parent = new GameRoot(1),
	};

	[Theory]
	[InlineData(0, 0, 0, 0, "0:0:0:0")]
	[InlineData(1, 7, 30, 0, "1:7:30:0")]
	[InlineData(12, 23, 59, 59, "12:23:59:59")]
	public void ReleaseWriter_FormatsUnpadded(int d, int h, int m, int s, string expected) {
		var xml = new ReleaseXElementEventWriter().ToXml(NewEvent(new TimeSpan(d, h, m, s)), new WriterSettings());
		Assert.Equal(expected, xml.Element("EventTime")!.Value);
	}

	[Theory]
	[InlineData(0, 0, 0, 0, "0:0:0:0")]
	[InlineData(3, 14, 5, 9, "3:14:5:9")]
	public void DemoWriter_FormatsUnpadded(int d, int h, int m, int s, string expected) {
		var xml = new DemoXElementEventWriter().ToXml(NewEvent(new TimeSpan(d, h, m, s)), new WriterSettings());
		Assert.Equal(expected, xml.Element("EventTime")!.Value);
	}

	[Theory]
	[InlineData(0, 0, 0, 0)]
	[InlineData(2, 9, 0, 1)]
	[InlineData(40, 23, 59, 59)]
	public void FormatThenParse_RoundTrips(int d, int h, int m, int s) {
		var time = new TimeSpan(d, h, m, s);
		var text = new ReleaseXElementEventWriter().ToXml(NewEvent(time), new WriterSettings()).Element("EventTime")!.Value;
		Assert.Equal(time, XElementExtensions.ParseTimeSpanString(text));
	}
}
