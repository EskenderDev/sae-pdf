using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SAE.Pdf.Core;
using SAE.Pdf.Data;
using SAE.Pdf.Expressions;

namespace SAE.Pdf;

/// <summary>
/// Compila un template JSON declarativo (nivel 2: para SAE Studio) a un
/// DocumentModel concreto, resolviendo IF/FORFOREACH/interpolación contra el contexto.
/// </summary>
public sealed class TemplateCompiler
{
    private readonly CompileScope _scope;

    private TemplateCompiler(DocumentContext context)
    {
        _scope = new CompileScope(context);
    }

    public static DocumentModel Compile(string json, object? data = null) =>
        new TemplateCompiler(data is DocumentContext ctx ? ctx : new DocumentContext(data)).Run(json);

    public static DocumentModel Compile(JsonElement template, object? data = null) =>
        new TemplateCompiler(data is DocumentContext ctx ? ctx : new DocumentContext(data)).Run(template);

    public static DocumentModel Compile(string json, DocumentContext context) =>
        new TemplateCompiler(context).Run(json);

    // ---------- entrada ----------

    private DocumentModel Run(string json)
    {
        var root = JsonSerializer.Deserialize<JsonElement>(json);
        return Run(root);
    }

    private DocumentModel Run(JsonElement root)
    {
        var model = new DocumentModel();

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var pageNode in root.EnumerateArray())
                model.Pages.Add(BuildPage(pageNode));
            return model;
        }

        if (root.TryGetProperty("pages", out var pagesNode) && pagesNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var pageNode in pagesNode.EnumerateArray())
                model.Pages.Add(BuildPage(pageNode));
            return model;
        }

        model.Pages.Add(BuildPage(root));
        return model;
    }

    // ---------- página ----------

    private PageTemplate BuildPage(JsonElement node)
    {
        var template = new PageTemplate();
        var settings = template.Settings;

        if (node.TryGetProperty("pageSize", out var sizeNode))
            settings = settings with { Size = ParsePageSize(sizeNode) };

        if (node.TryGetProperty("orientation", out var orientNode))
            settings = settings with { Orientation =
                Enum.TryParse<PageOrientation>(orientNode.GetString(), true, out var o) ? o : PageOrientation.Portrait };

        if (node.TryGetProperty("margin", out var marginNode))
            settings = settings with { Margin = ParseThickness(marginNode) };

        if (node.TryGetDouble("marginTop", out var mt)) settings = settings with { Margin = settings.Margin with { Top = mt } };
        if (node.TryGetDouble("marginBottom", out var mb)) settings = settings with { Margin = settings.Margin with { Bottom = mb } };
        if (node.TryGetDouble("marginLeft", out var ml)) settings = settings with { Margin = settings.Margin with { Left = ml } };
        if (node.TryGetDouble("marginRight", out var mr)) settings = settings with { Margin = settings.Margin with { Right = mr } };

        template.Settings = settings;

        if (node.TryGetProperty("header", out var headerNode))
            template.Header = BuildElement(headerNode);
        if (node.TryGetProperty("footer", out var footerNode))
            template.Footer = BuildElement(footerNode);
        if (node.TryGetProperty("content", out var contentNode))
            template.Content = BuildChildrenOrSingle(contentNode);
        if (node.TryGetProperty("watermark", out var wmNode))
            template.Watermark = BuildWatermark(wmNode);

        return template;
    }

    private Element BuildWatermark(JsonElement node)
    {
        string type = node.TryGetProperty("type", out var t) ? t.GetString() ?? "text" : "text";

        double opacity = node.TryGetDouble("opacity", out var op) ? op : 0.30;

        if (type == "image")
        {
            if (BuildImage(node) is ImageElement imgElem)
            {
                return WatermarkElement.Image(imgElem.Source, opacity,
                    node.TryGetDouble("maxSizeFraction", out var mf) ? mf : 0.5);
            }
            return EmptyElement.Instance;
        }

        string text = node.TryGetProperty("text", out var tn) ? tn.GetString() ?? "" : "";
        double fontSize = node.TryGetDouble("fontSize", out var fs) ? fs : 48;
        double rotation = node.TryGetDouble("rotation", out var rot) ? rot : 45;
        var color = Color.FromHex(TryGetStringProp(node, "color", out var c) ? c! : "#000000");

        var style = TextStyle.Default.WithSize(fontSize).Colored(color);
        return WatermarkElement.Text(text, style, rotation, opacity);
    }

    private static PageSize ParsePageSize(JsonElement node)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.String:
                return node.GetString()!.Trim().ToUpperInvariant() switch
                {
                    "A4" => PageSizes.A4,
                    "A5" => PageSizes.A5,
                    "LETTER" or "CARTA" => PageSizes.Letter,
                    "LEGAL" or "OFICIO" => PageSizes.Legal,
                    "TABLOID" => PageSizes.Tabloid,
                    "THERMAL80" or "TERMICA80" => PageSizes.Thermal80,
                    "THERMAL58" or "TERMICA58" => PageSizes.Thermal58,
                    _ => throw new TemplateException($"Tamaño de página desconocido: '{node.GetString()}'.")
                };
            case JsonValueKind.Object:
                double w = node.GetProperty("width").GetDouble();
                double h = node.GetProperty("height").GetDouble();
                return new PageSize(w, h);
            default:
                throw new TemplateException("'pageSize' debe ser string u objeto {width,height}.");
        }
    }

    private static Thickness ParseThickness(JsonElement node)
    {
        return node.ValueKind switch
        {
            JsonValueKind.Number => Thickness.Uniform(node.GetDouble()),
            JsonValueKind.Array when node.GetArrayLength() == 2 =>
                new Thickness(node[0].GetDouble(), node[1].GetDouble(), node[0].GetDouble(), node[1].GetDouble()),
            JsonValueKind.Array when node.GetArrayLength() == 4 =>
                new Thickness(node[0].GetDouble(), node[1].GetDouble(), node[2].GetDouble(), node[3].GetDouble()),
            _ => throw new TemplateException("'margin' debe ser número o arreglo [h,v] / [l,t,r,b].")
        };
    }

    // ---------- elementos ----------

    private Element BuildChildrenOrSingle(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            var items = new List<Element>();
            foreach (var child in node.EnumerateArray())
            {
                var built = BuildElement(child);
                items.Add(built);
            }
            return items.Count == 1 ? items[0] : new ColumnElement(items);
        }
        return BuildElement(node);
    }

    private List<Element> BuildChildList(JsonElement node, string arrayProperty = "children")
    {
        var result = new List<Element>();

        if (node.TryGetProperty(arrayProperty, out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
                result.Add(BuildElement(child));
        }
        else if (node.TryGetProperty("child", out var single))
        {
            result.Add(BuildElement(single));
        }

        return result;
    }

    private Element BuildElement(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.String)
            return new TextElement(Interpolate(node.GetString() ?? ""), TextStyle.Default);

        if (node.ValueKind != JsonValueKind.Object)
            throw new TemplateException($"Nodo de template inválido ({node.ValueKind}).");

        string type = node.TryGetProperty("type", out var t) ? t.GetString()?.ToLowerInvariant() ?? "" : "";

        var element = type switch
        {
            "text" => BuildText(node),
            "column" or "vstack" => BuildColumn(node),
            "row" or "hstack" => BuildRow(node),
            "table" => BuildTable(node),
            "image" => BuildImage(node),
            "line" => BuildLine(node),
            "spacer" => new SpacerElement(node.TryGetDouble("height", out var sh) ? Math.Max(0, sh) : 10),
            "pagebreak" or "page-break" => new PageBreakElement(),
            "if" or "condition" => BuildIf(node),
            "foreach" or "each" => BuildForEach(node),
            "group" or "container" or "padding" => BuildGroup(node),
            "stack" or "overlay" => BuildStack(node),
            "" => InferFromProps(node),
            _ => throw new TemplateException($"Tipo de elemento desconocido: '{type}'.")
        };

        if (node.TryGetProperty("showIf", out var showIf))
        {
            bool visible = Evaluate(showIf.GetString() ?? "");
            if (!visible)
                element = EmptyElement.Instance;
        }

        return element;
    }

    private Element InferFromProps(JsonElement node) =>
        node.TryGetProperty("text", out _)
            ? BuildTextStatic(node)
            : node.TryGetProperty("children", out _) || node.TryGetProperty("child", out _)
                ? throw new TemplateException("Nodo sin 'type'. Agregue \"type\":\"group\" para contenedores.")
                : EmptyElement.Instance;

    private TextElement BuildText(JsonElement node) => BuildTextStatic(node);

    private TextElement BuildTextStatic(JsonElement node)
    {
        string raw = GetStringProp(node, "text", "value") ?? "";
        string interpolated = Interpolate(raw);

        var style = BuildTextStyle(node);
        var element = new TextElement([new TextRunSpec(interpolated, style)]);

        if (TryGetStringProp(node, "align", out var align))
            element.Alignment = align?.ToLowerInvariant() switch
            {
                "center" or "centro" => HorizontalAlignment.Center,
                "right" or "derecha" => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Left
            };

        return element;
    }

    private static TextStyle BuildTextStyle(JsonElement node)
    {
        var style = TextStyle.Default;

        if (node.TryGetDouble("fontSize", out var fs)) style = style.WithSize(fs);
        if (node.TryGetProperty("bold", out var boldNode) && boldNode.ValueKind == JsonValueKind.True)
            style = style.Bold();
        if (node.TryGetProperty("italic", out var italicNode) && italicNode.ValueKind == JsonValueKind.True)
            style = style.Italic();
        if (TryGetStringPropStatic(node, "color", out var color))
            style = style.Colored(Color.FromHex(color!));
        if (TryGetStringPropStatic(node, "font", out var font))
            style = style.Typeface(font?.ToLowerInvariant() switch
            {
                "times" or "serif" => FontFamily.Times,
                "courier" or "mono" or "monospace" => FontFamily.Courier,
                _ => FontFamily.Helvetica
            });
        if (node.TryGetDouble("lineHeight", out var lh) && lh > 0)
            style = style with { LineHeightMultiplier = lh };

        return style;
    }

    private Element BuildColumn(JsonElement node)
    {
        var children = BuildChildList(node);
        double spacing = node.TryGetDouble("spacing", out var sp) ? sp : 0;
        return WrapDecorations(new ColumnElement(children, spacing), node);
    }

    private Element BuildRow(JsonElement node)
    {
        double spacing = node.TryGetDouble("spacing", out var sp) ? sp : 0;
        var children = new List<RowChild>();

        if (node.TryGetProperty("children", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in list.EnumerateArray())
            {
                if (child.ValueKind == JsonValueKind.Object && child.TryGetDouble("width", out var width))
                    children.Add(new RowChild(BuildElement(child), RowItemSizing.Constant, width));
                else if (child.ValueKind == JsonValueKind.Object && child.TryGetDouble("weight", out var weight))
                    children.Add(new RowChild(BuildElement(child), RowItemSizing.Relative, weight));
                else
                    children.Add(new RowChild(BuildElement(child), RowItemSizing.Auto, 0));
            }
        }
        else if (node.TryGetProperty("child", out var single))
        {
            children.Add(new RowChild(BuildElement(single), RowItemSizing.Auto, 0));
        }

        return WrapDecorations(new RowElement(children, spacing), node);
    }

    private Element BuildGroup(JsonElement node)
    {
        var children = BuildChildList(node);
        Element inner = children.Count == 1 ? children[0] : new ColumnElement(children);

        if (node.TryGetDouble("minHeight", out var mh))
            inner = new MinHeightElement(inner, mh);
        if (node.TryGetDouble("width", out var w))
            inner = new WidthElement(inner, w);

        return WrapDecorations(inner, node);
    }

    private Element WrapDecorations(Element inner, JsonElement node)
    {
        if (node.TryGetDouble("padding", out var padAll))
            inner = new PaddingElement(inner, Thickness.Uniform(padAll));
        else
        {
            bool hasPad = false;
            double left = GetPaddingSide(node, "paddingLeft", ref hasPad);
            double top = GetPaddingSide(node, "paddingTop", ref hasPad);
            double right = GetPaddingSide(node, "paddingRight", ref hasPad);
            double bottom = GetPaddingSide(node, "paddingBottom", ref hasPad);
            if (hasPad && (left > 0 || top > 0 || right > 0 || bottom > 0))
                inner = new PaddingElement(inner, new Thickness(left, top, right, bottom));

            if (node.TryGetDouble("paddingHorizontal", out var ph))
                inner = new PaddingElement(inner, Thickness.Horizontal(ph));
            if (node.TryGetDouble("paddingVertical", out var pv))
                inner = new PaddingElement(inner, Thickness.Vertical(pv));
        }

        if (node.TryGetProperty("background", out var bg))
            inner = new BackgroundElement(inner, Color.FromHex(bg.ValueKind == JsonValueKind.String ? bg.GetString()! : "#FFFFFF"));

        if (node.TryGetProperty("borderColor", out var borderColor))
        {
            double bw = node.TryGetDouble("borderWidth", out var bwVal) ? bwVal : 1;
            inner = new BorderElement(inner, bw, Color.FromHex(borderColor.GetString()!));
        }

        if (TryGetStringProp(node, "align", out var align))
            inner = align?.ToLowerInvariant() switch
            {
                "center" or "centro" => new AlignElement(inner, HorizontalAlignment.Center),
                "right" or "derecha" => new AlignElement(inner, HorizontalAlignment.Right),
                _ => inner
            };

        return inner;
    }

    private static double GetPaddingSide(JsonElement node, string prop, ref bool hasPad)
    {
        if (node.TryGetDouble(prop, out var v))
        {
            hasPad = true;
            return Math.Max(0, v);
        }
        return 0;
    }

    private Element BuildImage(JsonElement node)
    {
        ImageData imageData;

        if (node.TryGetProperty("data", out var dataNode))
        {
            var base64 = dataNode.GetString()!;
            int commaIndex = base64.IndexOf(',');
            if (commaIndex >= 0 && base64[..commaIndex].Contains("base64"))
                base64 = base64[(commaIndex + 1)..];
            imageData = ImageSniffer.Load(Convert.FromBase64String(base64));
        }
        else if (node.TryGetProperty("path", out var pathNode))
        {
            var path = Environment.ExpandEnvironmentVariables(pathNode.GetString()!);
            imageData = ImageSniffer.Load(path);
        }
        else
        {
            return EmptyElement.Instance;
        }

        var fit = TryGetStringProp(node, "fit", out var fitStr)
            ? fitStr?.ToLowerInvariant() switch
            {
                "stretch" => ImageFitMode.Stretch,
                "height" or "fitheight" => ImageFitMode.FitHeight,
                _ => ImageFitMode.FitWidth
            }
            : ImageFitMode.FitWidth;

        return new ImageElement(imageData, fit);
    }

    private Element BuildLine(JsonElement node)
    {
        var color = TryGetStringProp(node, "color", out var c) ? Color.FromHex(c!) : Color.Gray;
        double thickness = node.TryGetDouble("thickness", out var th) ? th : 1;

        double[]? dash = null;
        if (node.TryGetProperty("dash", out var dashNode) && dashNode.ValueKind == JsonValueKind.Array)
        {
            dash = dashNode.EnumerateArray().Select(d => d.GetDouble()).ToArray();
        }

        return new LineElement(color, thickness, dash);
    }

    private Element BuildIf(JsonElement node)
    {
        if (EvaluateBranches(node))
        {
            if (node.TryGetProperty("then", out var thenNode) && !IsNullOrUndefined(thenNode))
                return BuildChildrenOrSingle(thenNode);
        }
        else
        {
            if (node.TryGetProperty("elseIf", out var elseIfs) && elseIfs.ValueKind == JsonValueKind.Array)
            {
                foreach (var branch in elseIfs.EnumerateArray())
                {
                    if (!branch.TryGetProperty("condition", out var cond)) continue;
                    if (Evaluate(cond.GetString() ?? "") && branch.TryGetProperty("then", out var bThen) && !IsNullOrUndefined(bThen))
                        return BuildChildrenOrSingle(bThen);
                }
            }
            if (node.TryGetProperty("else", out var elseNode) && !IsNullOrUndefined(elseNode))
                return BuildChildrenOrSingle(elseNode);
        }
        return EmptyElement.Instance;
    }

    private static bool IsNullOrUndefined(JsonElement node) =>
        node.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;

    private bool EvaluateBranches(JsonElement node)
    {
        if (!node.TryGetProperty("condition", out var condition))
            return true;
        return Evaluate(condition.GetString() ?? "");
    }

    private Element BuildForEach(JsonElement node)
    {
        if (!node.TryGetProperty("path", out var pathNode))
            throw new TemplateException("foreach requiere 'path'.");

        var collection = _scope.Resolve(pathNode.GetString()!);
        if (collection is null)
            return EmptyElement.Instance;

        string alias = TryGetStringProp(node, "alias", out var a) && !string.IsNullOrEmpty(a) ? a : "item";
        var results = new List<Element>();

        foreach (var item in IterateCollection(collection))
        {
            _scope.Push(alias, item);
            try
            {
                if (node.TryGetProperty("template", out var tpl))
                    results.Add(BuildChildrenOrSingle(tpl));
                else
                    results.AddRange(BuildChildList(node));
            }
            finally
            {
                _scope.Pop();
            }
        }

        return results.Count == 1 ? results[0] : new ColumnElement(results);
    }

    private Element BuildStack(JsonElement node)
    {
        var layers = new List<Element>();
        if (node.TryGetProperty("layers", out var ls) && ls.ValueKind == JsonValueKind.Array)
        {
            foreach (var layer in ls.EnumerateArray())
                layers.Add(BuildElement(layer));
        }
        else
        {
            layers.AddRange(BuildChildList(node));
        }
        return new StackElement(layers);
    }

    // ---------- tabla ----------

    private Element BuildTable(JsonElement node)
    {
        var columns = new List<TableColumnDef>();

        if (node.TryGetProperty("columns", out var colsNode) && colsNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var col in colsNode.EnumerateArray())
            {
                columns.Add(col.ValueKind switch
                {
                    JsonValueKind.Number => TableColumnDef.Constant(col.GetDouble()),
                    JsonValueKind.String => TableColumnDef.Relative(double.Parse(col.GetString()!, CultureInfo.InvariantCulture)),
                    JsonValueKind.Object when col.TryGetProperty("width", out var w) => TableColumnDef.Constant(w.GetDouble()),
                    JsonValueKind.Object when col.TryGetProperty("weight", out var wt) => TableColumnDef.Relative(wt.GetDouble()),
                    _ => TableColumnDef.Relative(1)
                });
            }
        }

        var style = new TableStyle
        {
            DrawGrid = node.TryGetProperty("grid", out var grid) && (grid.ValueKind != JsonValueKind.False),
            GridColor = TryGetStringProp(node, "gridColor", out var gc) ? Color.FromHex(gc!) : new Color(203, 203, 203),
            GridWidth = node.TryGetDouble("gridWidth", out var gw) ? gw : 0.75,
        };

        if (node.TryGetProperty("cellPadding", out var cp))
            style = style with { CellPadding = ParseThickness(cp) };
        if (TryGetStringProp(node, "headerBackground", out var hb))
            style = style with { HeaderBackground = Color.FromHex(hb!) };

        var headerCells = new List<TableCell>();
        if (node.TryGetProperty("header", out var headerNode))
        {
            var cellsNode = headerNode.ValueKind == JsonValueKind.Array
                ? headerNode
                : headerNode.GetProperty("cells");
            foreach (var cellNode in cellsNode.EnumerateArray())
                headerCells.Add(BuildTableCell(cellNode, headerStyle: true));
        }

        var bodyRows = new List<IReadOnlyList<TableCell>>();

        if (node.TryGetProperty("rows", out var rowsNode) && rowsNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var rowNode in rowsNode.EnumerateArray())
            {
                bodyRows.Add(ParseRow(rowNode));
            }
        }

        if (node.TryGetProperty("foreach", out var feNode) && feNode.ValueKind == JsonValueKind.Object)
        {
            var collection = _scope.Resolve(feNode.GetProperty("path").GetString()!);
            string alias = feNode.TryGetProperty("alias", out var aliasNode) ? aliasNode.GetString() ?? "item" : "item";

            if (collection is not null)
            {
                foreach (var item in IterateCollection(collection))
                {
                    _scope.Push(alias, item);
                    try
                    {
                        bodyRows.Add(ParseRow(feNode.GetProperty("row")));
                    }
                    finally
                    {
                        _scope.Pop();
                    }
                }
            }
        }

        List<TableCell> ParseRow(JsonElement rowNode)
        {
            var cells = new List<TableCell>();
            var cellsNode = rowNode.ValueKind == JsonValueKind.Array
                ? rowNode
                : rowNode.GetProperty("cells");

            foreach (var cellNode in cellsNode.EnumerateArray())
                cells.Add(BuildTableCell(cellNode, headerStyle: false));

            return cells;
        }

        return WrapDecorations(new TableElement(columns, headerCells, bodyRows, style), node);
    }

    private TableCell BuildTableCell(JsonElement cellNode, bool headerStyle)
    {
        int span = 1;
        Element content;

        if (cellNode.ValueKind == JsonValueKind.String)
        {
            content = TextCell(Interpolate(cellNode.GetString() ?? ""), headerStyle);
        }
        else if (cellNode.ValueKind == JsonValueKind.Object && cellNode.TryGetProperty("span", out var spanNode))
        {
            span = spanNode.GetInt32();
            content = cellNode.TryGetProperty("type", out _)
                ? BuildElement(cellNode)
                : TextCell(Interpolate(GetStringProp(cellNode, "text", "value") ?? ""), headerStyle, cellNode);
        }
        else if (cellNode.ValueKind == JsonValueKind.Object && cellNode.TryGetProperty("type", out _))
        {
            content = BuildElement(cellNode);
        }
        else
        {
            content = TextCell(Interpolate(GetStringProp(cellNode, "text", "value") ?? ""), headerStyle, cellNode);
        }

        return new TableCell(content, span);
    }

    private TextElement TextCell(string text, bool headerStyle, JsonElement? props = null)
    {
        var style = headerStyle ? TextStyle.Default.Bold() : TextStyle.Default;

        if (props.HasValue)
        {
            var p = props.Value;
            if (p.TryGetDouble("fontSize", out var fs)) style = style.WithSize(fs);
            if (p.TryGetProperty("bold", out var b) && b.ValueKind == JsonValueKind.True) style = style.Bold();
            if (TryGetStringProp(p, "color", out var c)) style = style.Colored(Color.FromHex(c!));
        }

        return new TextElement([new TextRunSpec(text, style)]);
    }

    // ---------- scope / evaluación ----------

    private string Interpolate(string text) => _scope.Interpolate(text);

    private bool Evaluate(string expression) => _scope.Evaluate(expression);

    private static IEnumerable<object?> IterateCollection(object collection)
    {
        if (collection is JsonElement { ValueKind: JsonValueKind.Array } arr)
        {
            foreach (var el in arr.EnumerateArray())
                yield return el;
            yield break;
        }

        if (collection is System.Collections.IEnumerable en and not string)
        {
            foreach (var item in en)
                yield return item;
        }
    }

    // helpers de acceso JSON

    internal static string? GetStringProp(JsonElement node, params string[] names)
    {
        foreach (var name in names)
        {
            if (node.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString();
        }
        return null;
    }

    private static bool TryGetStringProp(JsonElement node, string name, out string? value)
    {
        value = null;
        if (node.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
        {
            value = v.GetString();
            return true;
        }
        return false;
    }

    private static bool TryGetStringPropStatic(JsonElement node, string name, out string? value) =>
        TryGetStringProp(node, name, out value);
}

public sealed class TemplateException(string message) : Exception(message);

/// <summary>Pila de scopes para foreach: resuelve rutas contra el item activo y hace fallback al documento.</summary>
internal sealed class CompileScope(DocumentContext context)
{
    private readonly List<(string Alias, object Value)> _scopes = [];

    public void Push(string alias, object value) => _scopes.Add((alias, value));

    public void Pop()
    {
        if (_scopes.Count > 0)
            _scopes.RemoveAt(_scopes.Count - 1);
    }

    public object? Resolve(string path)
    {
        for (int i = _scopes.Count - 1; i >= 0; i--)
        {
            var (alias, value) = _scopes[i];
            if (string.Equals(path, alias, StringComparison.OrdinalIgnoreCase))
                return value;
            if (path.StartsWith(alias + ".", StringComparison.OrdinalIgnoreCase))
                return PathResolver.ResolvePath(value, path[(alias.Length + 1)..]);
        }
        return context.Resolve(path);
    }

    public bool Evaluate(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return false;
        return new ExpressionEvaluator(new ScopeResolver(this)).EvaluateCondition(expression);
    }

    private string ResolvePathText(string path) => ValueFormatter.Format(Resolve(path), null);

    public string Interpolate(string template)
    {
        if (string.IsNullOrWhiteSpace(template))
            return string.Empty;

        return TokenRegex().Replace(template, match =>
        {
            var body = match.Groups[1].Value.Trim();

            // {{page}} y {{pages}} se reservan para el renderizador,
            // que los resuelve por página al serializar.
            if (body.Equals("page", StringComparison.OrdinalIgnoreCase) ||
                body.Equals("pages", StringComparison.OrdinalIgnoreCase))
                return match.Value;

            string path = body;
            string? format = null;
            int colon = body.IndexOf(':');
            if (colon >= 0)
            {
                path = body[..colon].Trim();
                format = body[(colon + 1)..].Trim();
            }
            var value = Resolve(path);
            return ValueFormatter.IsUndefined(value) ? string.Empty : ValueFormatter.Format(value, format);
        });
    }

    private static Regex TokenRegex() => _tokenRegex;

    private static readonly Regex _tokenRegex = new(@"\{\{([^{}]+)\}\}", RegexOptions.Compiled);

    private sealed class ScopeResolver(CompileScope scope) : IVariableResolver
    {
        public object? Resolve(string path) => scope.Resolve(path);
    }
}
