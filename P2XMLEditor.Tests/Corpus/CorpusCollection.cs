using Xunit;

namespace P2XMLEditor.Tests.CorpusTests;

/// <summary>
/// Corpus tests share loaded VMs (see Infrastructure.Corpus.Load), so they run in one collection,
/// i.e. sequentially, rather than racing on the same VirtualMachine instance.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class CorpusCollection {
	public const string Name = "Corpus";
}
