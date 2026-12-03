# P2XMLEditor

A WinForms editor for Pathologic 2 virtual machine (VM) XML.

## Running the tests

The solution includes `P2XMLEditor.Tests`, an xunit project. It targets `net8.0-windows`, like the
editor, so you need the .NET 8 SDK on Windows:

```
dotnet test P2XMLEditor.Tests
```

### What is covered

- **Corpus round-trip** (`CorpusTests.RoundTripTests`): each VM under `VirtualMachines/` is loaded
  with the matching reader (release, demo or alpha, picked from the folder layout), saved with
  default `WriterSettings` in the same format to a temp directory, and every original file is
  compared with its output.
  - `*_CanonicalEqual` must pass. XML is compared after canonicalization (declaration, BOM,
    indentation, comments and attribute order ignored; `.gz` files decompressed). Localization `.txt`
    files are compared line by line, ignoring the BOM and the newline style. A missing or extra
    output file also fails the test.
  - `*_ByteIdentical` reports files that are canonically equal but whose bytes differ. These tests
    are **skipped**, not failed, when there are differences (known gaps). The skip reason and the
    test output list the files.
  - `Version.xml` is not compared, because the app writes it separately with `VersionXmlGenerator`.
- **Validator** (`CorpusTests.ValidatorTests`): runs `VmValidator.RunAll` on
  `Release/PathologicSandbox`. The test fails if any check throws or reports an `Error` issue.
- **Unit tests** (`Unit/`): the demo/alpha `BranchVariantInfo` value split and join
  (`MESS&CAST&INFO`), the `ActionLoopInfo` split and join (`NEXT&LOOP&PARAM`), the `EventTime`
  format and parse (`d:h:m:s`), and the layout-preserving localization writer.

### Filtering

Every test has a `Category` trait (`Unit` or `Corpus`). Corpus tests also have a `Corpus` trait
(`Release`, `Demo` or `Alpha`), and the byte comparisons have `Kind=ByteIdentical`.

```
dotnet test P2XMLEditor.Tests --filter "Category=Unit"
dotnet test P2XMLEditor.Tests --filter "Corpus=Release"
dotnet test P2XMLEditor.Tests --filter "Category=Corpus&Corpus!=Demo&Corpus!=Alpha"
dotnet test P2XMLEditor.Tests --filter "Kind!=ByteIdentical"
dotnet test P2XMLEditor.Tests --logger "console;verbosity=detailed"   # show per-file diff output
```

### Environment variables

| Variable | Effect |
| --- | --- |
| `P2_VM_ROOT` | Folder that holds `Release/`, `P2Demo/` and `Alpha/`. The default is the first `VirtualMachines` folder found above the test binaries, which is the repo copy. A VM that is not found is skipped. |
| `P2_TEMPLATES_PATH` | Folder of template `*.xml.gz` files passed to the reader. The default is an empty folder, so no templates are loaded. |
| `P2_KEEP_OUTPUT` | If set, the round-trip output under `%TEMP%\P2XMLEditor.Tests\` is kept for inspection. |

The corpus tests load each VM once and share it, so they run sequentially in one xunit collection.
Loading `PathologicSandbox` takes a while and a fair amount of memory.

## Documentation

- [Validation checks](docs/validation.md)
- [Release / Demo / Alpha format differences](docs/format-differences.md)
