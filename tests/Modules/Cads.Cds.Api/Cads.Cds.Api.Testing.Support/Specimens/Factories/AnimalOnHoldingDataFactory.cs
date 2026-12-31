using AutoFixture;
using Cads.Cds.Api.Core.Domain.Entities.Animals;
using Cads.Cds.Api.Testing.Support.Constants.Bovine.Data;
using Cads.Cds.Api.Testing.Support.Specimens.Builders;

namespace Cads.Cds.Api.Testing.Support.Specimens.Factories;

public class AnimalOnHoldingDataFactory
{
    public static List<AnimalOnHolding> CreateMockData()
    {
        var animals = new List<AnimalOnHolding>();

        animals.AddRange(Create(TestAnimalConstants.KnownCph, "Oakfield Farm",
            TestAnimalConstants.KnownCphAnimalCount, idOffset: 0));

        // A second holding proves the CPH filter isolates results
        animals.AddRange(Create(TestAnimalConstants.OtherCph, "Elm Farm",
            TestAnimalConstants.OtherCphAnimalCount, idOffset: 1000));

        return animals;
    }

    // New fixture per holding so each gets its own builder instance
    private static List<AnimalOnHolding> Create(string cph, string locationName, int count, int idOffset)
    {
        var fixture = new Fixture();
        fixture.Customizations.Add(new AnimalOnHoldingBuilder(cph, locationName, idOffset));

        return [.. fixture.CreateMany<AnimalOnHolding>(count)];
    }
}