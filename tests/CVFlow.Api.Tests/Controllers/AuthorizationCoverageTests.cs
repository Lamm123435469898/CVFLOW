using System;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;
using CVFlow.Api.Controllers;

namespace CVFlow.Api.Tests.Controllers;

public class AuthorizationCoverageTests
{
    private static readonly HashSet<(Type Controller, string Action)> AnonymousActions = new()
    {
        (typeof(AuthController), nameof(AuthController.Login)),
        (typeof(AccountActionsController), nameof(AccountActionsController.RequestVerification)),
        (typeof(AccountActionsController), nameof(AccountActionsController.RequestReset)),
        (typeof(AccountActionsController), nameof(AccountActionsController.Verify)),
        (typeof(AccountActionsController), nameof(AccountActionsController.Reset)),
        (typeof(MarketplaceController), nameof(MarketplaceController.Jobs)),
        (typeof(MarketplaceController), nameof(MarketplaceController.Job)),
        (typeof(MarketplaceController), nameof(MarketplaceController.Register)),
        (typeof(PublicInterviewsController), nameof(PublicInterviewsController.GetAvailableSlots)),
        (typeof(PublicInterviewsController), nameof(PublicInterviewsController.SelectSlot)),
        (typeof(N8nWebhooksController), nameof(N8nWebhooksController.HandleInterviewEvent))
    };

    [Fact]
    public void RoutedActions_MatchApprovedAnonymousAndRoleBoundaries()
    {
        // Act: Find all controllers in the API assembly
        var controllerTypes = typeof(JobsController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .ToList();

        // Assert: Ensure we found them
        Assert.NotEmpty(controllerTypes);

        var observedAnonymous = new HashSet<(Type Controller, string Action)>();
        foreach (var type in controllerTypes)
        {
            var controllerAuthorization = type.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToArray();
            var controllerAllowsAnonymous = type.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();
            var actions = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => method.GetCustomAttributes<HttpMethodAttribute>(inherit: true).Any())
                .ToArray();
            Assert.NotEmpty(actions);

            foreach (var action in actions)
            {
                var allowsAnonymous = controllerAllowsAnonymous || action.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();
                var expectedAnonymous = AnonymousActions.Contains((type, action.Name));
                Assert.True(allowsAnonymous == expectedAnonymous,
                    $"Unexpected anonymous-access policy on {type.Name}.{action.Name}. AllowAnonymous overrides Authorize.");
                if (allowsAnonymous)
                {
                    observedAnonymous.Add((type, action.Name));
                    continue;
                }

                var authorization = controllerAuthorization.Concat(action.GetCustomAttributes<AuthorizeAttribute>(inherit: true)).ToArray();
                Assert.NotEmpty(authorization);
                var expectedRoles = type == typeof(AuthController) && action.Name == nameof(AuthController.LogoutAll)
                    ? new[] { "Recruiter", "Admin", "Candidate" } : type == typeof(MarketplaceController) &&
                    action.Name is nameof(MarketplaceController.Check) or nameof(MarketplaceController.Checks) or
                        nameof(MarketplaceController.ChecksPage) or nameof(MarketplaceController.Applications) or
                        nameof(MarketplaceController.ApplicationsPage) or nameof(MarketplaceController.Apply)
                    ? new[] { "Candidate" } : new[] { "Recruiter", "Admin" };
                var actualRoles = authorization.SelectMany(a => (a.Roles ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).ToHashSet();
                Assert.True(actualRoles.SetEquals(expectedRoles), $"Unexpected role policy on {type.Name}.{action.Name}.");
            }
        }
        Assert.True(observedAnonymous.SetEquals(AnonymousActions), "The explicit public endpoint inventory must match current routed actions.");
    }

    [Fact]
    public void AuthController_Login_IsAllowAnonymous()
    {
        var loginMethod = typeof(AuthController).GetMethod(nameof(AuthController.Login));
        Assert.NotNull(loginMethod);

        var hasAllowAnonymous = loginMethod.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true).Any();
        Assert.True(hasAllowAnonymous, "Login endpoint must have [AllowAnonymous] attribute.");
    }
}
