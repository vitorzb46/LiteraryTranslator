using System.Text;
using System.Xml;
using LiteraryTranslator.Core.Data;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S5-2: exports a project's translation memory as TMX 1.4b with System.Xml.
/// </summary>
public sealed class ResourceExportService
{
    private readonly TmRepository _translationMemory;
    private readonly GlossaryRepository _glossary;

    public ResourceExportService(TmRepository translationMemory, GlossaryRepository glossary)
    {
        _translationMemory = translationMemory;
        _glossary = glossary;
    }

    public ExportResult ExportTm(long projectId, string path, string sourceLanguage, string targetLanguage)
    {
        try
        {
            var units = _translationMemory.GetByProject(projectId);
            var settings = new XmlWriterSettings
            {
                Indent = true,
                Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            };

            using var writer = XmlWriter.Create(path, settings);
            writer.WriteStartDocument();
            writer.WriteStartElement("tmx");
            writer.WriteAttributeString("version", "1.4");

            writer.WriteStartElement("header");
            writer.WriteAttributeString("creationtool", "LiteraryTranslator");
            writer.WriteAttributeString("creationtoolversion", "1.0");
            writer.WriteAttributeString("datatype", "plaintext");
            writer.WriteAttributeString("segtype", "sentence");
            writer.WriteAttributeString("adminlang", "en");
            writer.WriteAttributeString("srclang", sourceLanguage);
            writer.WriteAttributeString("o-tmf", "LiteraryTranslator");
            writer.WriteEndElement();

            writer.WriteStartElement("body");
            foreach (var unit in units)
            {
                writer.WriteStartElement("tu");
                WriteTuv(writer, sourceLanguage, unit.Source);
                WriteTuv(writer, targetLanguage, unit.Target);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha ao exportar TMX: {exception.Message}");
        }
    }

    public ExportResult ExportGlossary(long projectId, string path, string sourceLanguage, string targetLanguage)
    {
        try
        {
            var entries = _glossary.GetByProject(projectId);
            var settings = new XmlWriterSettings
            {
                Indent = true,
                Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            };

            using var writer = XmlWriter.Create(path, settings);
            writer.WriteStartDocument();
            writer.WriteStartElement("martif");
            writer.WriteAttributeString("type", "TBX-Basic");
            writer.WriteAttributeString("xml", "lang", XmlNamespace, sourceLanguage);

            writer.WriteStartElement("martifHeader");
            writer.WriteStartElement("fileDesc");
            writer.WriteStartElement("sourceDesc");
            writer.WriteElementString("p", "LiteraryTranslator");
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();

            writer.WriteStartElement("text");
            writer.WriteStartElement("body");
            foreach (var entry in entries)
            {
                writer.WriteStartElement("termEntry");
                WriteLangSet(writer, sourceLanguage, entry.Source);
                WriteLangSet(writer, targetLanguage, entry.Target, entry.Note);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha ao exportar TBX: {exception.Message}");
        }
    }

    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private static void WriteLangSet(XmlWriter writer, string language, string term, string? note = null)
    {
        writer.WriteStartElement("langSet");
        writer.WriteAttributeString("xml", "lang", XmlNamespace, language);
        writer.WriteStartElement("tig");
        writer.WriteElementString("term", term);
        if (!string.IsNullOrWhiteSpace(note))
        {
            writer.WriteElementString("descrip", note);
        }

        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteTuv(XmlWriter writer, string language, string text)
    {
        writer.WriteStartElement("tuv");
        writer.WriteAttributeString("xml", "lang", "http://www.w3.org/XML/1998/namespace", language);
        writer.WriteStartElement("seg");
        writer.WriteString(text);
        writer.WriteEndElement();
        writer.WriteEndElement();
    }
}
