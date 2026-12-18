using Xunit;

// GameStateService and the catalogs are shared singletons; tests run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
