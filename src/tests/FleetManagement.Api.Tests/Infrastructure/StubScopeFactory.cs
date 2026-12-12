using Microsoft.Extensions.DependencyInjection;

namespace FleetManagement.Api.Tests.Infrastructure;

/// <summary>
/// A scope factory that hands out a fixed set of services.
/// </summary>
/// <remarks>
/// The exception handler resolves the uniqueness detector from the request's scope, because
/// the handler is a singleton and the detector is scoped. A test that exercises the handler's
/// translation directly needs a scope that resolves one — so this stub answers with
/// whatever the test supplies, and with nothing when the test supplies nothing.
/// </remarks>
public sealed class StubScopeFactory : IServiceScopeFactory
{
    private readonly IReadOnlyDictionary<Type, object> _services;

    public StubScopeFactory(IReadOnlyDictionary<Type, object>? services = null)
    {
        _services = services ?? new Dictionary<Type, object>();
    }

    public IServiceScope CreateScope() => new StubScope(_services);

    private sealed class StubScope : IServiceScope
    {
        public StubScope(IReadOnlyDictionary<Type, object> services)
        {
            ServiceProvider = new StubServiceProvider(services);
        }

        public IServiceProvider ServiceProvider { get; }

        public void Dispose()
        {
        }

        private sealed class StubServiceProvider : IServiceProvider
        {
            private readonly IReadOnlyDictionary<Type, object> _services;

            public StubServiceProvider(IReadOnlyDictionary<Type, object> services)
            {
                _services = services;
            }

            public object? GetService(Type serviceType)
                => _services.TryGetValue(serviceType, out var service) ? service : null;
        }
    }
}
