using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Deed.Infrastructure.Persistence.Postgres;

internal sealed class UtcDateTimeOffsetConverter()
    : ValueConverter<DateTimeOffset, DateTimeOffset>(
        value => value.ToUniversalTime(),
        value => value.ToUniversalTime());
