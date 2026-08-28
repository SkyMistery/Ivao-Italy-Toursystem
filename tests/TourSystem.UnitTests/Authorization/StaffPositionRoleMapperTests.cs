using TourSystem.Application.Authorization;

namespace TourSystem.UnitTests.Authorization;

public sealed class StaffPositionRoleMapperTests
{
    /// <summary>La mappatura di ARCHITETTURA §4.1, quella di default per l'Italia.</summary>
    private static readonly RoleMappingRule[] RegoleIT =
    [
        new() { Match = ["IT-DIR", "IT-ADIR", "IT-FOC", "IT-FOAC"], Role = TourSystemRoles.DivisionAdmin },
        new() { MatchPattern = @"^IT-FOA\d+$", Role = TourSystemRoles.TourManager },
        new() { EligibleForManualGrant = "^IT-.+$", Role = TourSystemRoles.Validator },
    ];

    [Theory]
    [InlineData("IT-AOA1 IT-T03", 2)]
    [InlineData("  IT-DIR   IT-FOA1  ", 2)]
    [InlineData("IT-DIR", 1)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void LeCarichePerRestanoUnaStringaSeparataDaSpazi(string? claim, int attese)
    {
        Assert.Equal(attese, StaffPositionRoleMapper.ParsePositions(claim).Count);
    }

    [Fact]
    public void IlDirettoreDiDivisioneDiventaAmministratore()
    {
        var esito = StaffPositionRoleMapper.Derive(["IT-DIR"], RegoleIT);

        Assert.Contains(TourSystemRoles.DivisionAdmin, esito.Granted);

        // L'implicazione non si materializza: è una riga sola in user_role.
        Assert.Single(esito.Granted);
        Assert.Contains(TourSystemRoles.TourManager, TourSystemRoles.Expand(esito.Granted));
        Assert.Contains(TourSystemRoles.Validator, TourSystemRoles.Expand(esito.Granted));
    }

    [Fact]
    public void ChiEnelFodDiventaTourManagerSenzaCheNessunoGlieloAssegni()
    {
        var esito = StaffPositionRoleMapper.Derive(["IT-FOA3"], RegoleIT);

        Assert.Contains(TourSystemRoles.TourManager, esito.Granted);
        Assert.DoesNotContain(TourSystemRoles.DivisionAdmin, esito.Granted);
    }

    [Fact]
    public void IlValidatoreNonSiDerivaMaiDaSolo_maLoStaffPuoRiceverlo()
    {
        var esito = StaffPositionRoleMapper.Derive(["IT-AOA1", "IT-T03"], RegoleIT);

        Assert.Empty(esito.Granted);
        Assert.Contains(TourSystemRoles.Validator, esito.EligibleForManualGrant);
    }

    [Fact]
    public void UnPilotaQualunqueNonPuoEssereNominatoValidatoreNemmenoPerErrore()
    {
        var esito = StaffPositionRoleMapper.Derive([], RegoleIT);

        Assert.Empty(esito.Granted);
        Assert.Empty(esito.EligibleForManualGrant);
    }

    [Fact]
    public void UnaCaricaDiUnAltraDivisioneNonDaNulla()
    {
        var esito = StaffPositionRoleMapper.Derive(["CH-DIR", "FR-FOA1"], RegoleIT);

        Assert.Empty(esito.Granted);
        Assert.Empty(esito.EligibleForManualGrant);
    }

    [Fact]
    public void ChiHaGiaIlRuoloNonCompareFraIDesignabili()
    {
        var regole = RegoleIT.Concat([
            new RoleMappingRule { MatchPattern = "^IT-DIR$", Role = TourSystemRoles.Validator },
        ]);

        var esito = StaffPositionRoleMapper.Derive(["IT-DIR"], regole);

        Assert.Contains(TourSystemRoles.Validator, esito.Granted);
        Assert.DoesNotContain(TourSystemRoles.Validator, esito.EligibleForManualGrant);
    }

    [Fact]
    public void UnaRegexpScrittaMaleNonBloccaIlLogin()
    {
        var regole = new[]
        {
            new RoleMappingRule { MatchPattern = "^(IT-", Role = TourSystemRoles.TourManager },
        };

        // Deve fallire in modo riconoscibile, non restare appesa.
        Assert.ThrowsAny<ArgumentException>(
            () => StaffPositionRoleMapper.Derive(["IT-FOA1"], regole));
    }
}
