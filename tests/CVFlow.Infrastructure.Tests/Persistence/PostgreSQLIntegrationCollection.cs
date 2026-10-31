using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

/// <summary>
/// xUnit collection definition that forces all PostgreSQL integration tests
/// to run sequentially on a single test thread.
///
/// This prevents cross-test interference from parallel transactions on the
/// shared cvflow_test database. Concurrency tests within the suite still
/// test real concurrency — they launch Tasks internally.
/// </summary>
[CollectionDefinition("PostgreSQL Integration", DisableParallelization = true)]
public class PostgreSQLIntegrationCollection { }
