using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ehb_connect.Server.Skills
{
    public static class SkillsServiceCollectionExtensions
    {
        /// <summary>Services behind the skills API (docs/features/skills-model-design.md, PR 3).</summary>
        public static IServiceCollection AddSkillsApi(this IServiceCollection services, IConfiguration configuration)
        {
            // Optional "SkillGraph" config section; checked at startup, not on the first request.
            services.AddOptions<SkillGraphCacheOptions>()
                .Bind(configuration.GetSection(SkillGraphCacheOptions.SectionName))
                .Validate(o => o.CheckInterval > TimeSpan.Zero, "SkillGraph:CheckInterval must be positive.")
                .ValidateOnStart();

            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<ISkillGraphSource, EfSkillGraphSource>();
            services.AddSingleton<ISkillGraphProvider, SkillGraphCache>();

            return services;
        }
    }
}
