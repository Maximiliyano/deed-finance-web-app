using Deed.Application.BankContacts.Requests;
using Deed.Application.BankContacts.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankContacts;

internal static class BankContactExtensions
{
    internal static BankContactResponse ToResponse(this BankContact contact)
        => new(
            contact.Id,
            contact.Name,
            contact.Kind.ToString(),
            contact.IsOwn,
            [.. contact.Identifiers.OrderBy(i => i.Id).Select(i => new BankContactIdentifierResponse(i.Type.ToString(), i.Value))]);

    internal static bool TryNormalize(
        this IReadOnlyList<BankContactIdentifierRequest> requests,
        out List<(BankContactIdentifierType Type, string Value)> identifiers)
    {
        identifiers = [];

        foreach (var request in requests)
        {
            if (!Enum.TryParse<BankContactIdentifierType>(request.Type, true, out var type))
            {
                return false;
            }

            var value = BankIdentifierNormalizer.Normalize(type, request.Value);

            if (value is null)
            {
                return false;
            }

            if (!identifiers.Contains((type, value)))
            {
                identifiers.Add((type, value));
            }
        }

        return true;
    }
}
