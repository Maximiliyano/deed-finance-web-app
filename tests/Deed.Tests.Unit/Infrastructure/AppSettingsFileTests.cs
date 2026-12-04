using System.Reflection;
using Deed.Application.Abstractions.Settings;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Deed.Tests.Unit.Infrastructure;

public sealed class AppSettingsFileTests
{
    private static readonly IConfigurationRoot Configuration = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .Build();

    public static TheoryData<string> SettingsNames()
    {
        var names = new TheoryData<string>();

        foreach (var type in SettingsTypes())
        {
            names.Add(type.Name);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(SettingsNames))]
    public void SettingsClass_HasItsSectionAndEveryValueInAppSettings(string name)
    {
        // Arrange
        var type = SettingsTypes().Single(t => t.Name == name);
        var section = Configuration.GetSection(name);

        // Act
        var missing = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is not null)
            .Where(p => IsRequiredValue(p) && !section.GetSection(p.Name).Exists())
            .Select(p => p.Name)
            .ToList();

        // Assert
        section.Exists().Should().BeTrue($"{name} must be defined in appsettings.json");
        missing.Should().BeEmpty($"{name} must not rely on defaults in code");
    }

    [Theory]
    [MemberData(nameof(SettingsNames))]
    public void SettingsClass_HasNoDefaultsInCode(string name)
    {
        // Arrange
        var type = SettingsTypes().Single(t => t.Name == name);
        var instance = Activator.CreateInstance(type)!;

        // Act
        var withDefault = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is not null && IsValueType(p.PropertyType) && p.PropertyType != typeof(bool))
            .Where(p => !Equals(p.GetValue(instance), Activator.CreateInstance(p.PropertyType)))
            .Select(p => p.Name)
            .ToList();

        var stringsWithDefault = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is not null && p.PropertyType == typeof(string))
            .Where(p => p.GetValue(instance) is not null)
            .Select(p => p.Name)
            .ToList();

        // Assert
        withDefault.Should().BeEmpty();
        stringsWithDefault.Should().BeEmpty();
    }

    private static IEnumerable<Type> SettingsTypes()
        => typeof(BankSettings).Assembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: "Deed.Application.Abstractions.Settings" } && t.Name.EndsWith("Settings", StringComparison.Ordinal));

    private static bool IsRequiredValue(PropertyInfo property)
        => property.GetCustomAttribute<System.Runtime.CompilerServices.RequiredMemberAttribute>() is not null
            || property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) is null;

    private static bool IsValueType(Type type)
        => type.IsValueType && Nullable.GetUnderlyingType(type) is null;
}
