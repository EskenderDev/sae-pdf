using System.Text.Json;
using SAE.Pdf;
using SAE.Pdf.Data;
using SAE.Pdf.Expressions;

namespace SAE.Pdf.Tests;

public class ExpressionTests
{
    private readonly Dictionary<string, object?> _data = new()
    {
        ["nombre"] = "Ana",
        ["edad"] = 35,
        ["precio"] = 12.5,
        ["activo"] = true,
        ["items"] = new List<object?>
        {
            new Dictionary<string, object?> { ["total"] = 100.0 },
            new Dictionary<string, object?> { ["total"] = 250.5 }
        },
        ["cliente"] = new Dictionary<string, object?> { ["exonerado"] = false, ["nombre"] = "Beta SA" }
    };

    private object? Eval(string expr) =>
        new ExpressionEvaluator(new PathVariableResolver(_data)).Evaluate(expr);

    [Theory]
    [InlineData("1 + 2 * 3", 7.0)]
    [InlineData("(1 + 2) * 3", 9.0)]
    [InlineData("10 / 4", 2.5)]
    [InlineData("edad >= 18 && activo", true)]
    [InlineData("edad < 18 || false", false)]
    [InlineData("nombre == 'Ana'", true)]
    [InlineData("cliente.nombre == 'Beta SA'", true)]
    [InlineData("!cliente.exonerado", true)]
    [InlineData("count(items)", 2.0)]
    [InlineData("sum(items.total)", 350.5)]
    [InlineData("!empty(items)", true)]
    [InlineData("empty(items[5])", true)]
    public void Expresiones_SeEvaluanCorrectamente(string expr, object expected)
    {
        var result = Eval(expr);
        Assert.Equal(Convert.ToDouble(expected), Convert.ToDouble(result), 6);
    }

    [Fact]
    public void Rutas_ResuelvenDiccionariosAnidados()
    {
        Assert.Equal("Beta SA", PathResolver.ResolvePath(_data, "cliente.nombre"));
        Assert.Equal(100.0, Convert.ToDouble(PathResolver.ResolvePath(_data, "items[0].total")), 6);
        Assert.Null(PathResolver.ResolvePath(_data, "no.existe.aqui"));
    }

    [Fact]
    public void JsonElement_SeResuelvePorRuta()
    {
        var json = JsonDocument.Parse("""{ "empresa": { "nombre": "Zeta" }, "items": [1, 2, 3] }""");
        Assert.Equal("Zeta", PathResolver.ResolvePath(json.RootElement, "empresa.nombre")?.ToString());
        Assert.Equal(3.0, Convert.ToDouble(PathResolver.ResolvePath(json.RootElement, "items.count")), 6);
    }
}

public class DocumentContextTests
{
    private static DocumentContext Ctx() => DocumentContext.FromDictionary(new Dictionary<string, object?>
    {
        ["cliente"] = new Dictionary<string, object?> { ["nombre"] = "Gama Ltda", ["saldo"] = 1234.5678 },
        ["total"] = 500
    });

    [Fact]
    public void Interpolate_ReemplazaVariables()
    {
        var ctx = Ctx();
        Assert.Equal("Cliente: Gama Ltda", ctx.Interpolate("Cliente: {{cliente.nombre}}"));
    }

    [Fact]
    public void Interpolate_FormateaNumeros()
    {
        var ctx = Ctx();
        Assert.Equal("Saldo: 1,234.57", ctx.Interpolate("Saldo: {{cliente.saldo:N2}}"));
    }

    [Fact]
    public void Evaluate_CondicionesComplejas()
    {
        var ctx = Ctx();
        Assert.True(ctx.Evaluate("total > 100"));
        Assert.False(ctx.Evaluate("total > 1000"));
        Assert.True(ctx.Evaluate("cliente.nombre != null && total >= 500"));
    }

    [Fact]
    public void Set_Y_Get_Roundtrip()
    {
        var ctx = Ctx();
        ctx.Set("extra.codigo", "X1");
        Assert.Equal("X1", ctx.GetString("extra.codigo"));
    }

    [Fact]
    public void Variables_Inexistentas_DevuelvenVacio()
    {
        var ctx = Ctx();
        Assert.Equal("", ctx.GetString("fantasma.profundidad"));
        Assert.Equal("N/D", ctx.GetString("fantasma", "N/D"));
    }
}
