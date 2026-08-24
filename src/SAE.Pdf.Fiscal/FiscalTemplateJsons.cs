namespace SAE.Pdf.Fiscal;

/// <summary>
/// Templates JSON de referencia (nivel 2 del motor) para SAE Studio.
/// SAE.Pdf los compila con TemplateCompiler; el mismo JSON sirve para
/// PDF ahora y para impresión térmica/otros renderers después.
/// </summary>
public static class FiscalTemplateJsons
{
    public const string Invoice = """
    {
      "pageSize": "A4",
      "margin": 34,
      "title": "Factura electrónica",

      "header": {
        "type": "column",
        "spacing": 4,
        "children": [
          {
            "type": "row",
            "children": [
              {
                "type": "column",
                "width": 0,
                "weight": 1,
                "children": [
                  { "type": "text", "text": "{{company.name}}", "bold": true, "fontSize": 13 },
                  { "type": "text", "text": "Cédula jurídica: {{company.taxId}}   Tel: {{company.phone}}", "fontSize": 8.5, "color": "#555555" }
                ]
              },
              {
                "type": "if",
                "condition": "company.logo != null",
                "then": { "type": "image", "path": "{{company.logo}}" }
              },
              {
                "type": "group",
                "width": 180,
                "children": [
                  { "type": "text", "text": "FACTURA ELECTRÓNICA", "bold": true, "fontSize": 10.5, "color": "#FFFFFF", "background": "#1F3B57", "align": "center" },
                  { "type": "text", "text": "Consecutivo: {{document.consecutive}}", "fontSize": 9, "borderColor": "#CCCCCC" },
                  { "type": "text", "text": "Fecha: {{document.date}}", "fontSize": 9 }
                ]
              }
            ]
          },
          { "type": "line", "color": "#CCCCCC", "thickness": 0.75 }
        ]
      },

      "content": {
        "type": "column",
        "spacing": 8,
        "paddingVertical": 6,
        "children": [
          {
            "type": "group",
            "borderColor": "#CCCCCC",
            "padding": 8,
            "child": {
              "type": "column",
              "children": [
                { "type": "text", "text": "CLIENTE: {{customer.name}} ({{customer.taxIdType}} {{customer.taxId}})", "fontSize": 9.5 },
                { "type": "text", "text": "Correo: {{customer.email}}", "fontSize": 8.5, "showIf": "customer.email" }
              ]
            }
          },

          {
            "type": "table",
            "grid": true,
            "cellPadding": 4,
            "headerBackground": "#F0F3F7",
            "columns": [ { "width": 52 }, { "weight": 1 }, { "width": 46 }, { "width": 62 }, { "width": 72 } ],
            "header": [
              "Código", "Descripción", "Cant.", "P. Unit", "Total"
            ],
            "foreach": {
              "path": "items",
              "alias": "item",
              "row": [
                "{{item.code}}",
                { "text": "{{item.description}}" },
                { "text": "{{item.quantity}}" },
                { "text": "{{item.unitPrice}}" },
                { "text": "{{item.total}}", "bold": true }
              ]
            }
          },

          {
            "type": "if",
            "condition": "totals.discount > 0",
            "then": { "type": "text", "text": "Descuento aplicado: CRC {{totals.discount:N2}}", "color": "#B23A3A", "bold": true },
            "else": null
          },
          {
            "type": "if",
            "condition": "customer.exonerated",
            "then": { "type": "text", "text": "CLIENTE EXONERADO DE IMPUESTOS", "bold": true, "background": "#FFF8E1" }
          },

          {
            "type": "column",
            "align": "right",
            "width": 235,
            "children": [
              { "type": "text", "text": "Subtotal:  CRC {{totals.subTotal:N2}}", "fontSize": 9 },
              { "type": "text", "text": "Impuesto:  CRC {{totals.tax:N2}}", "fontSize": 9 },
              { "type": "text", "text": "TOTAL:     CRC {{totals.grandTotal:N2}}", "bold": true, "fontSize": 11 },
              { "type": "line", "color": "#1F3B57", "thickness": 1.2 }
            ]
          },

          {
            "type": "if",
            "condition": "notes.text",
            "then": {
              "type": "group",
              "borderColor": "#CCCCCC",
              "padding": 6,
              "child": { "type": "text", "text": "{{notes.text}}", "fontSize": 8.5 }
            }
          }
        ]
      },

      "footer": {
        "type": "row",
        "children": [
          { "type": "text", "text": "Documento autorizado según resolución DGT", "fontSize": 7, "color": "#888888", "weight": 1 },
          { "type": "text", "text": "Página {{page}} de {{pages}}", "fontSize": 7.5, "color": "#888888", "width": 95 }
        ]
      }
    }
    """;

    public const string ThermalReceipt = """
    {
      "pageSize": "THERMAL80",
      "margin": 12,
      "content": {
        "type": "column",
        "spacing": 3,
        "children": [
          { "type": "text", "text": "{{company.name}}", "bold": true, "fontSize": 11, "align": "center" },
          { "type": "text", "text": "TIQUETE ELECTRÓNICO", "bold": true, "fontSize": 9, "align": "center" },
          { "type": "line", "thickness": 0.5 },
          { "type": "text", "text": "{{document.consecutive}}", "fontSize": 8, "align": "center" },
          { "type": "line", "thickness": 0.5 },
          {
            "type": "foreach",
            "path": "items",
            "alias": "item",
            "template": {
              "type": "column",
              "child": {
                "type": "row",
                "children": [
                  { "type": "text", "text": "{{item.quantity}} x {{item.description}}", "fontSize": 7.5, "weight": 1 },
                  { "type": "text", "text": "{{item.total}}", "bold": true, "fontSize": 7.5, "width": 60 }
                ]
              }
            }
          },
          { "type": "line", "thickness": 0.5 },
          { "type": "text", "text": "TOTAL: CRC {{totals.grandTotal:N2}}", "bold": true, "fontSize": 10, "align": "center" },
          { "type": "text", "text": "!Gracias por su compra!", "fontSize": 8, "align": "center" }
        ]
      }
    }
    """;
}
