# SPFE

Implementación de código abierto para la integración con la **Solución Pública de Facturación Electrónica (SPFE)** de la Agencia Estatal de Administración Tributaria (AEAT).

> [!NOTE]
> Proyecto en fase inicial. Incluye integración REST con Kivu, serialización JSON propia y un perfil inicial UBL 2.5 con firma XMLDSig y cliente de validación/envío a preproducción AEAT. El perfil UBL implementado se limita a facturas ordinarias nacionales en EUR con IVA general. El 31/12/2026 la AEAT validó y aceptó en preproducción una factura generada, firmada y enviada con esta biblioteca.

## ¿Qué es la SPFE?

La SPFE es la plataforma pública de facturación electrónica entre empresarios y profesionales, gestionada por la AEAT. Forma parte del sistema español de factura electrónica junto con las plataformas privadas de intercambio, y actúa además como repositorio de facturas.

Las facturas se representan en **UBL**. Las validaciones de la SPFE comprenden las de la norma europea **EN 16931**, las reglas de negocio y las validaciones propias de la plataforma.

## Objetivo

Facilitar a los sistemas de facturación la comunicación con los servicios web de la SPFE: remisión, anulación, consulta y descarga de facturas, y suministro de sus estados.

## Quickstart: envío de una factura a la AEAT en el entorno de pruebas

El siguiente ejemplo crea una factura, la convierte a UBL 2.5, la firma, la valida y la envía al entorno de preproducción de la AEAT. `AeatTestClient` sólo se conecta a preproducción. Para profundizar más, consulte la [wiki del proyecto](https://github.com/mdiago/SPFE/wiki).

> [!IMPORTANT]
> Se necesita un certificado electrónico vigente, con clave privada, que autorice a actuar en nombre del emisor. Sustituya los datos del ejemplo por los suyos: la AEAT comprueba los NIF, y el número de factura debe ser nuevo en cada prueba.

Para utilizar la biblioteca, añada a su solución una referencia al proyecto `SPFE` correspondiente a su versión de .NET. Las llamadas con `await` deben estar dentro de un método `async`.

### C#
```C#
using SPFE.Business.Invoice;
using SPFE.Net.Aeat;
using SPFE.Security;
using SPFE.Ubl;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;

// Creamos una instancia de la clase factura
var invoice = new Invoice("GIT-EJ-0001", new DateTime(2026, 12, 31), "B72877814")
{
    InvoiceType = "380", // Factura ordinaria
    CurrencyID = "EUR",
    SellerName = "WEFINZ GANDIA SL",
    BuyerID = "B44531218",
    BuyerName = "WEFINZ SOLUTIONS SL",
    DueDate = new DateTime(2027, 1, 31),
    Text = "PRESTACION SERVICIOS DESARROLLO SOFTWARE",
    InvoiceLines = new List<InvoiceLine>()
    {
        new InvoiceLine()
        {
            ItemPosition = 1,
            ItemName = "Servicios de desarrollo de software",
            Quantity = 1,
            UnitOfMeasure = "C62", // Unidad
            NetPrice = 100,
            NetAmount = 100,
            TaxesOutputRate = 21
        }
    }
};

// Datos que necesita el formato UBL: domicilios y medio de pago
var options = new UblInvoiceOptions()
{
    Seller = new Party()
    {
        Address = "Calle de ejemplo 1",
        City = "Gandia",
        PostalCode = "46701",
        Region = "VALENCIA",
        CountryID = "ES"
    },
    Buyer = new Party()
    {
        Address = "Calle de ejemplo 2",
        City = "Burriana",
        PostalCode = "12530",
        Region = "CASTELLÓN",
        CountryID = "ES"
    },
    PaymentMeansCode = "30",          // Transferencia
    Iban = "ES9121000418450200051332" // IBAN del emisor, sin espacios
};

// Generamos el documento UBL 2.5
var xml = UblInvoiceSerializer.Serialize(invoice, options);

// Cargamos el certificado del almacén de Windows por su huella
using (var certificate = CertificateStore.Find("HUELLA_DEL_CERTIFICADO", StoreLocation.CurrentUser))
{
    // Firmamos la factura
    var signed = UblDocumentSigner.Sign(xml, certificate);

    using (var client = new AeatTestClient(certificate))
    {
        // Validamos la factura: esta operación no la registra
        var response = await client.ValidateAsync(signed);

        // Enviamos sólo si la validación es correcta
        if (response.Accepted)
            response = await client.SendAsync(signed, invoice.SellerID);

        // Consultamos el resultado
        Debug.Print($"Respuesta de la AEAT: {response.ResponseCode} {response.Description} {response.Fault}");
        Debug.Print($"Acuse: {response.ReceiptId}");

        // Detalle de la factura: localizador si se ha enviado, o errores
        foreach (var result in response.Invoices)
            Debug.Print($"{result.InvoiceId}: {result.Code} {result.Description} {result.Locator}");
    }
}
```

### VB
```VB
Imports SPFE.Business.Invoice
Imports SPFE.Net.Aeat
Imports SPFE.Security
Imports SPFE.Ubl
Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Security.Cryptography.X509Certificates

' Creamos una instancia de la clase factura
Dim invoice = New Invoice("GIT-EJ-0001", New DateTime(2026, 12, 31), "B72877814") With {
    .InvoiceType = "380",
    .CurrencyID = "EUR",
    .SellerName = "WEFINZ GANDIA SL",
    .BuyerID = "B44531218",
    .BuyerName = "WEFINZ SOLUTIONS SL",
    .DueDate = New DateTime(2027, 1, 31),
    .Text = "PRESTACION SERVICIOS DESARROLLO SOFTWARE",
    .InvoiceLines = New List(Of InvoiceLine) From {
        New InvoiceLine() With {
            .ItemPosition = 1,
            .ItemName = "Servicios de desarrollo de software",
            .Quantity = 1,
            .UnitOfMeasure = "C62",
            .NetPrice = 100,
            .NetAmount = 100,
            .TaxesOutputRate = 21
        }
    }
}

' Datos que necesita el formato UBL: domicilios y medio de pago (30, transferencia)
Dim options = New UblInvoiceOptions() With {
    .Seller = New Party() With {
        .Address = "Calle de ejemplo 1",
        .City = "Gandia",
        .PostalCode = "46701",
        .Region = "VALENCIA",
        .CountryID = "ES"
    },
    .Buyer = New Party() With {
        .Address = "Calle de ejemplo 2",
        .City = "Burriana",
        .PostalCode = "12530",
        .Region = "CASTELLÓN",
        .CountryID = "ES"
    },
    .PaymentMeansCode = "30",
    .Iban = "ES9121000418450200051332"
}

' Generamos el documento UBL 2.5
Dim xml = UblInvoiceSerializer.Serialize(invoice, options)

' Cargamos el certificado del almacén de Windows por su huella
Using certificate = CertificateStore.Find("HUELLA_DEL_CERTIFICADO", StoreLocation.CurrentUser)

    ' Firmamos la factura
    Dim signed = UblDocumentSigner.Sign(xml, certificate)

    Using client = New AeatTestClient(certificate)

        ' Validamos la factura: esta operación no la registra
        Dim response = Await client.ValidateAsync(signed)

        ' Enviamos sólo si la validación es correcta
        If response.Accepted Then response = Await client.SendAsync(signed, invoice.SellerID)

        ' Consultamos el resultado
        Debug.Print($"Respuesta de la AEAT: {response.ResponseCode} {response.Description} {response.Fault}")
        Debug.Print($"Acuse: {response.ReceiptId}")

        ' Detalle de la factura: localizador si se ha enviado, o errores
        For Each result In response.Invoices
            Debug.Print($"{result.InvoiceId}: {result.Code} {result.Description} {result.Locator}")
        Next

    End Using

End Using
```

`Accepted` sólo es `true` cuando la AEAT acepta la factura; una respuesta HTTP 200 no es suficiente. No hay reintentos automáticos: si se corta la conexión durante `SendAsync`, compruebe el estado de la factura en la AEAT antes de repetir el envío.

También puede hacer la prueba sin escribir código con el [ejecutable de ejemplo](Examples/SPFE.Preproduction/README.md).

## Integración REST con Kivu

La biblioteca distingue el API REST propio de Irene Solutions de los servicios SOAP de la AEAT. El cliente REST utiliza el contrato existente de Kivu: POST con JSON UTF-8 en bruto, contenido `application/x-www-form-urlencoded`, y los campos `ServiceKey` y `TransactionID`.

```csharp
using SPFE.Business.Invoice;
using SPFE.Config;
using SPFE.Net.Rest;
using System;

Settings.Current.Api = new Api()
{
    EndPointCreate = "https://example.invalid/Kivu/Taxes/SPFE/Invoices/Create",
    ServiceKey = Environment.GetEnvironmentVariable("SPFE_SERVICE_KEY")
};

var invoice = new Invoice("2026/001", new DateTime(2026, 12, 24), "B12345678")
{
    SellerName = "Empresa de ejemplo",
    BuyerID = "B87654321",
    CurrencyID = "EUR"
};

// Cuando el backend esté disponible y se hayan configurado sus URLs reales:
// dynamic response = ApiClient.Create(invoice);
```

Los endpoints son configurables y no apuntan a ningún servicio real por defecto. Los métodos de consulta, descarga, estados y validación son puntos de entrada del cliente, pendientes de acordar sus contratos de negocio con el backend. No realizan operaciones contra la AEAT. Las claves no deben guardarse en el repositorio. El cliente exige HTTPS, no sigue redirecciones ni reintenta automáticamente las operaciones.

La serialización y deserialización utilizan la implementación propia de Irene Solutions, recuperada de FACe: `JsonSerializable`, serializadores por tipo (`Json.Serializer`), analizador léxico (`JsonLexer`), tokens y lector (`JsonParserReader`). No requiere una biblioteca JSON externa ni conversiones intermedias a XML.

El serializador mantiene los nombres de Kivu mediante `JsonAttribute` y omite propiedades nulas. Las cantidades cero y los booleanos falsos se conservan salvo exclusión explícita con `ExcludeOnDefault`. Las fechas conservan el formato histórico de Kivu (fecha y hora representadas como se informan, con sufijo Z, sin conversión de zona horaria); las respuestas dinámicas mantienen las fechas como cadenas y la conversión tipada recupera DateTime. Los binarios se representan en Base64. Los números se interpretan como `decimal` (incluida la notación exponencial, dentro de su rango y precisión). Se rechazan documentos mal formados, nombres duplicados y anidaciones excesivas. Los errores HTTP se exponen mediante `ApiException`; su cuerpo de respuesta puede contener datos confidenciales.

### Compilación y pruebas

La solución comparte los fuentes de `NetCore/Src` con los proyectos .NET Framework 4.6.1, 4.7.2 y 4.8. El proyecto moderno utiliza .NET 8. Para .NET Framework deben estar disponibles TLS 1.2 y los certificados de confianza del sistema operativo.

```shell
dotnet build SPFE.sln
dotnet test Test/SPFE.Test.csproj
```

Las pruebas REST y AEAT usan transportes simulados y no necesitan credenciales ni servidores. Las pruebas UBL validan contra los XSD normativos de OASIS UBL 2.5 incluidos en `Test/Fixtures/Ubl25`; las de firma emplean un certificado temporal. La validación XSD no sustituye las reglas semánticas de la AEAT.

## UBL, firma y preproducción AEAT

La guía de uso, alcance, firma, resultados y ejecución está en [Examples/SPFE.Preproduction/README.md](Examples/SPFE.Preproduction/README.md).

- `UblInvoiceSerializer.Serialize(invoice, options)` genera un `XmlDocument` UBL 2.5 a partir de las líneas de la factura, sin modificar el contrato JSON ni los totales del objeto original.
- `UblDocumentSigner.Sign(document, certificate)` firma una copia con XMLDSig enveloped RSA-SHA256 dentro de la extensión UBL. `Verify` comprueba la integridad y correspondencia con el certificado esperado; no valida confianza PKI, revocación ni sellos de tiempo. No es una implementación XAdES.
- `AeatTestClient.ValidateAsync` valida una factura mediante SOAP 1.2. `SendAsync` envía una factura por petición mediante SOAP 1.2, ebMS 3.0 y MIME. Los destinos están fijados a preproducción y no hay reintentos automáticos ni redirecciones.

En .NET 8 se utiliza `System.Security.Cryptography.Xml` 8.0.5. Los proyectos .NET Framework utilizan los componentes del sistema; para firma RSA-SHA256 se requiere un runtime con soporte para ese algoritmo en `SignedXml` (recomendado .NET Framework 4.8 actualizado). El destino net461 utiliza `WebRequestHandler` y requiere que el host habilite TLS 1.2 mediante la configuración del runtime/sistema; la biblioteca no modifica las opciones TLS globales. La compilación de un destino no acredita su ejecución en un runtime antiguo.

## Servicios web de la SPFE

| Servicio | Estado en este repositorio |
| --- | --- |
| Remisión de factura electrónica | Cliente PRE implementado, una factura por petición; envío aceptado en preproducción |
| Anulación de factura electrónica | Pendiente |
| Consulta de facturas y estados por identificador | Pendiente |
| Consulta de facturas y estados por filtro | Pendiente |
| Descarga de factura por identificador | Pendiente |
| Descarga de factura por localizador | Pendiente |
| Suministro de estados por el destinatario | Pendiente |
| Suministro de estados por el emisor | Pendiente |
| Validación de factura electrónica (solo en preproducción) | Cliente PRE implementado; validación aceptada en preproducción |

## Calendario de aplicación

Plazos contados desde la entrada en vigor de la Orden HAC/1028/2026, el 6 de octubre de 2026:

| Fecha | Obligados | Obligación |
| --- | --- | --- |
| 06/10/2027 | Empresarios y profesionales con volumen de operaciones superior a 8 millones de euros | Expedir, remitir y recibir factura electrónica, e informar de los estados de factura y pago |
| 06/10/2028 | Resto de empresarios y profesionales | Expedir, remitir y recibir factura electrónica |
| 06/10/2028 | Personas jurídicas con volumen igual o inferior a 8 millones de euros | Informar de los estados de factura y pago |
| 06/10/2029 | Personas físicas y entidades en régimen de atribución de rentas | Informar de los estados de factura y pago |

Fuente: [nota informativa de la AEAT](https://sede.agenciatributaria.gob.es/Sede/todas-noticias/2026/octubre/7/solucion-publica-facturacion-electronica.html).

## Documentación oficial

- [Página de la SPFE en el portal de desarrolladores de la AEAT](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Solucion_Publica_de_Facturacion_Electronica__SPFE_/Solucion_Publica_de_Facturacion_Electronica__SPFE_.html)
- [Anexo I: factura electrónica y mensajes de estado](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/A1-Proyecto-OM-FE.pdf)
- [Anexo II: mensaje de estados de pago, rechazo, cobro o impago](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/A2-Proyecto-OM-FE.pdf)
- [WSDL de los servicios web](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/wsdl_xsd.zip)
- [Catálogo de servicios web](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/CatalogoServicios.pdf)
- [Formatos de entrada y salida](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/FormatosEntradaSalida.pdf)
- [Ejemplos de peticiones y respuestas](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Solucion_Publica_de_Facturacion_Electronica__SPFE_/SPFE___Descripcion_de_servicios_web/Ejemplos_de_peticiones_y_respuestas_de_servicios_web/Ejemplos_de_peticiones_y_respuestas_de_servicios_web.html)
- [Ejemplo básico de factura UBL](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/factura.xml)
- [Validaciones de la factura electrónica](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/Validaciones_Factura_Electronica.pdf)
- [Reglas de negocio del Anexo I](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/ReglasNegocio_AnexoUno.pdf)
- [Reglas de negocio del Anexo II](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/ReglasNegocio_AnexoDos.pdf)
- [Códigos de error](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Solucion_Publica_de_Facturacion_Electronica__SPFE_/SPFE___Validaciones_y_errores/Listado_de_codigos_de_error/Listado_de_codigos_de_error.html)
- [Portal de pruebas externas](https://preportal.aeat.es)

## Normativa

- Ley 18/2022, de 28 de septiembre, de creación y crecimiento de empresas.
- [Real Decreto 238/2026, de 25 de marzo](https://www.boe.es/buscar/act.php?id=BOE-A-2026-7295), que desarrolla el sistema de facturación electrónica obligatoria entre empresarios y profesionales.
- [Orden HAC/1028/2026, de 2 de octubre](https://www.boe.es/buscar/act.php?id=BOE-A-2026-20587), que regula la SPFE.

## Contribuir

Las sugerencias, dudas y errores se pueden comunicar en [Issues](https://github.com/mdiago/SPFE/issues). También se aceptan *pull requests*.

## Licencia

Distribuido bajo licencia [AGPL-3.0](LICENSE).

## Aviso

Este proyecto es independiente y no está afiliado a la AEAT ni respaldado por ella. En caso de discrepancia prevalecen la normativa y la documentación oficial.
