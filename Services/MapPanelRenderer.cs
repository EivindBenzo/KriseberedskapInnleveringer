using HeimevernetInnlevering1.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace HeimevernetInnlevering1.Services;

/// <summary>Tegner delvisningen _MapPanel til en tekststreng, slik at kontrollerne slipper å bygge HTML selv.</summary>
public interface IMapPanelRenderer
{
    Task<string> RenderAsync(ActionContext context, MapPanelViewModel model);
}

public sealed class MapPanelRenderer(ICompositeViewEngine viewEngine, ITempDataProvider tempDataProvider) : IMapPanelRenderer
{
    private const string PartialName = "_MapPanel";

    public async Task<string> RenderAsync(ActionContext context, MapPanelViewModel model)
    {
        var result = viewEngine.FindView(context, PartialName, isMainPage: false);
        if (!result.Success)
            throw new InvalidOperationException($"Fant ikke delvisningen {PartialName}.");

        await using var writer = new StringWriter();
        var viewData = new ViewDataDictionary<MapPanelViewModel>(new EmptyModelMetadataProvider(), new ModelStateDictionary())
        {
            Model = model
        };
        var viewContext = new ViewContext(context, result.View, viewData,
            new TempDataDictionary(context.HttpContext, tempDataProvider), writer, new HtmlHelperOptions());
        await result.View.RenderAsync(viewContext);
        return writer.ToString();
    }
}
