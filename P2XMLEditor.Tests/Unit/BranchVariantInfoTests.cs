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

/// <summary>Demo/Alpha encode each branch variant as one value "&lt;Name&gt;MESS&amp;CAST&amp;INFO&lt;Type&gt;".</summary>
[Trait("Category", "Unit")]
public class BranchVariantInfoTests {
	private const string Sep = "MESS&amp;CAST&amp;INFO"; // escaped for embedding in XML text

	private static string BranchXml(string? variantList) =>
		"<Branch><object id=\"10\">" +
		"<BranchType>STATE_TYPE_CASE_BRANCH</BranchType>" +
		(variantList ?? "") +
		"<Owner>1</Owner><Name>b</Name><Parent>2</Parent>" +
		"</object></Branch>";

	private static RawBranchData LoadSingle(string xml) {
		using var file = new TempFile(xml);
		var raws = new List<RawBranchData>();
		new DemoXElementBranchLoader().ProcessFile(file.Path, raws);
		return Assert.Single(raws);
	}

	[Fact]
	public void Loader_SplitsNameAndTypeAtSeparator() {
		var raw = LoadSingle(BranchXml(
			$"<BranchVariantInfo.List><value>msgA{Sep}Boolean</value><value>{Sep}Int32</value></BranchVariantInfo.List>"));

		Assert.NotNull(raw.BranchVariantInfo);
		Assert.Equal(new[] { ("msgA", "Boolean"), ("", "Int32") }, raw.BranchVariantInfo!);
	}

	[Fact]
	public void Loader_ValueWithoutSeparator_IsAllName() {
		var raw = LoadSingle(BranchXml("<BranchVariantInfo.List><value>justName</value></BranchVariantInfo.List>"));
		Assert.Equal(new[] { ("justName", "") }, raw.BranchVariantInfo!);
	}

	[Fact]
	public void Loader_SplitsAtFirstSeparatorOnly() {
		var raw = LoadSingle(BranchXml($"<BranchVariantInfo.List><value>a{Sep}b{Sep}c</value></BranchVariantInfo.List>"));
		Assert.Equal(new[] { ("a", "b" + "MESS&CAST&INFO" + "c") }, raw.BranchVariantInfo!);
	}

	[Fact]
	public void Loader_EmptyList_IsEmptyNotNull() {
		var raw = LoadSingle(BranchXml("<BranchVariantInfo.List />"));
		Assert.NotNull(raw.BranchVariantInfo);
		Assert.Empty(raw.BranchVariantInfo!);
	}

	[Fact]
	public void Loader_MissingList_IsNull() {
		var raw = LoadSingle(BranchXml(null));
		Assert.Null(raw.BranchVariantInfo);
	}

	private static Branch NewBranch(List<BranchVariantInfo>? variants) => new(10) {
		BranchConditions = [],
		BranchType = BranchType.Case,
		BranchVariantInfo = variants,
		EntryPoints = [],
		Owner = new GameRoot(1),
		Parent = new Graph(2),
		Name = "b",
	};

	[Fact]
	public void Writer_JoinsNameAndTypeWithSeparator() {
		var branch = NewBranch([
			new BranchVariantInfo { Name = "msgA", Type = "Boolean" },
			new BranchVariantInfo { Name = "msgB", Type = "Int32" },
		]);

		var xml = new DemoXElementBranchWriter().ToXml(branch, new WriterSettings());

		var values = xml.Element("BranchVariantInfo.List")!.Elements("value").Select(v => v.Value).ToArray();
		Assert.Equal(new[] { "msgAMESS&CAST&INFOBoolean", "msgBMESS&CAST&INFOInt32" }, values);
	}

	[Fact]
	public void Writer_NullVariants_OmitsList() {
		var xml = new DemoXElementBranchWriter().ToXml(NewBranch(null), new WriterSettings());
		Assert.Null(xml.Element("BranchVariantInfo.List"));
	}

	[Fact]
	public void WriterThenLoader_RoundTrips() {
		var branch = NewBranch([
			new BranchVariantInfo { Name = "msgA", Type = "Boolean" },
			new BranchVariantInfo { Name = "", Type = "Single" },
		]);
		var obj = new DemoXElementBranchWriter().ToXml(branch, new WriterSettings());

		var raw = LoadSingle(new XElement("Branch", obj).ToString(SaveOptions.DisableFormatting));

		Assert.Equal(new[] { ("msgA", "Boolean"), ("", "Single") }, raw.BranchVariantInfo!);
	}
}
