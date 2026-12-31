# SPFE

Implementación de código abierto para la integración con la **Solución Pública de Facturación Electrónica (SPFE)** de la Agencia Estatal de Administración Tributaria (AEAT).

> [!NOTE]
> Proyecto en fase inicial. Incluye integración REST con Kivu, serialización JSON propia y un perfil inicial UBL 2.5 con firma XMLDSig y cliente de validación/envío a preproducción AEAT. El perfil UBL implementado se limita a facturas ordinarias nacionales en EUR con IVA general. La aceptación real en la AEAT debe comprobarse con una prueba de integración y su acuse.

## ¿Qué es la SPFE?

La SPFE es la plataforma pública de facturación electrónica entre empresarios y profesionales, gestionada por la AEAT. Forma parte del sistema español de factura electrónica junto con las plataformas privadas de intercambio, y actúa además como repositorio de facturas.

Las facturas se representan en **UBL**. Las validaciones de la SPFE comprenden las de la norma europea **EN 16931**, las reglas de negocio y las validaciones propias de la plataforma.

## Objetivo

Facilitar a los sistemas de facturación la comunicación con los servicios web de la SPFE: remisión, anulación, consulta y descarga de facturas, y suministro de sus estados.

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
| Remisión de factura electrónica | Cliente PRE implementado, una factura por petición; aceptación real pendiente de prueba con certificado |
| Anulación de factura electrónica | Pendiente |
| Consulta de facturas y estados por identificador | Pendiente |
| Consulta de facturas y estados por filtro | Pendiente |
| Descarga de factura por identificador | Pendiente |
| Descarga de factura por localizador | Pendiente |
| Suministro de estados por el destinatario | Pendiente |
| Suministro de estados por el emisor | Pendiente |
| Validación de factura electrónica (solo en preproducción) | Cliente PRE implementado; validación real pendiente de prueba con certificado |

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
