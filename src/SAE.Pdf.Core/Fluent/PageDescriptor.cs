namespace SAE.Pdf.Core;

public sealed class PageDescriptor
{
    public PageTemplate Template { get; } = new();

    public PageDescriptor Size(PageSize size)
    {
        Template.Settings = Template.Settings with { Size = size };
        return this;
    }

    public PageDescriptor Orientation(PageOrientation orientation)
    {
        Template.Settings = Template.Settings with { Orientation = orientation };
        return this;
    }

    public PageDescriptor Margin(double all)
    {
        Template.Settings = Template.Settings with { Margin = Thickness.Uniform(all) };
        return this;
    }

    public PageDescriptor Margin(double horizontal, double vertical)
    {
        Template.Settings = Template.Settings with { Margin = new Thickness(horizontal, vertical, horizontal, vertical) };
        return this;
    }

    public PageDescriptor MarginLeft(double v) { Template.Settings = Template.Settings with { Margin = Template.Settings.Margin with { Left = v } }; return this; }
    public PageDescriptor MarginRight(double v) { Template.Settings = Template.Settings with { Margin = Template.Settings.Margin with { Right = v } }; return this; }
    public PageDescriptor MarginTop(double v) { Template.Settings = Template.Settings with { Margin = Template.Settings.Margin with { Top = v } }; return this; }
    public PageDescriptor MarginBottom(double v) { Template.Settings = Template.Settings with { Margin = Template.Settings.Margin with { Bottom = v } }; return this; }

    /// <summary>Se repite en la parte superior de cada página generada.</summary>
    public PageDescriptor Header(Action<Container> configure)
    {
        var header = new Container(element => Template.Header = element);
        configure(header);
        return this;
    }

    /// <summary>Se repite al final de cada página (usa {{page}} y {{pages}}).</summary>
    public PageDescriptor Footer(Action<Container> configure)
    {
        var footer = new Container(element => Template.Footer = element);
        configure(footer);
        return this;
    }

    public PageDescriptor Content(Action<Container> configure)
    {
        var content = new Container(element => Template.Content = element);
        configure(content);
        return this;
    }

    /// <summary>Marca de agua de texto diagonal sobre toda la página.</summary>
    public PageDescriptor WatermarkText(string text, double fontSize = 48, string color = "#000000",
        double opacity = 0.30, double rotation = 45)
    {
        Template.Watermark = WatermarkElement.Text(
            text, TextStyle.Default.WithSize(fontSize).Colored(Color.FromHex(color)), rotation, opacity);
        return this;
    }

    /// <summary>Marca de agua con imagen/logotipo centrado.</summary>
    public PageDescriptor WatermarkImage(ImageData image, double opacity = 0.25, double maxSizeFraction = 0.5)
    {
        Template.Watermark = WatermarkElement.Image(image, opacity, maxSizeFraction);
        return this;
    }

    public PageDescriptor WatermarkImage(string imagePath, double opacity = 0.25, double maxSizeFraction = 0.5)
    {
        Template.Watermark = WatermarkElement.Image(ImageSniffer.Load(imagePath), opacity, maxSizeFraction);
        return this;
    }
}
