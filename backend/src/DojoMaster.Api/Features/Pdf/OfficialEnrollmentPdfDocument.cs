using System.Globalization;
using System.Text.RegularExpressions;
using DojoMaster.Api.Data.Entities;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DojoMaster.Api.Features.Pdf;

public sealed class QuestPdfEnrollmentPdfGenerator : IEnrollmentPdfGenerator
{
    public byte[] Generate(EnrollmentPdfModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var document = new OfficialEnrollmentPdfDocument(model);
        return document.GeneratePdf();
    }
}

public sealed partial class OfficialEnrollmentPdfDocument(EnrollmentPdfModel model) : IDocument
{
    private const string DefaultPrimaryColor = "#B91C1C";
    private const string DefaultSecondaryColor = "#1E293B";
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly string[] ParqQuestionsPage1 =
    [
        "1. Algum médico já disse que você possui algum problema de coração ou pressão arterial e que só deveria realizar atividade física supervisionado por profissionais de saúde?",
        "2. Você sente dores no peito quando pratica atividade física?",
        "3. Você apresenta desequilíbrio devido à tontura e/ou perda momentânea de consciência?",
        "4. Você possui algum problema ósseo ou articular que poderia ser piorado pela atividade física?",
        "5. Você toma atualmente algum medicamento de uso contínuo?"
    ];

    private static readonly string[] ParqQuestionsPage2 =
    [
        "6. Você está em tratamento médico para pressão arterial ou problemas cardíacos?",
        "7. Você já realizou algum tratamento ou cirurgia anterior que comprometa a prática de atividade física?",
        "8. Você sabe de alguma outra razão pela qual a atividade física possa comprometer sua saúde?"
    ];

    private readonly string _primaryColor = NormalizeHexColor(model.Academy.PrimaryColor, DefaultPrimaryColor);
    private readonly string _secondaryColor = NormalizeHexColor(model.Academy.SecondaryColor, DefaultSecondaryColor);

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"Ficha de Cadastro - {model.Student.FullName}",
        Author = model.Academy.AcademyName,
        Subject = "Ficha de Cadastro, PAR-Q e Termo de Responsabilidade"
    };

    public void Compose(IDocumentContainer container)
    {
        container.Page(ComposePage1);
        container.Page(ComposePage2);
        container.Page(ComposePage3);
        container.Page(ComposePage4);
    }

    private void ConfigurePage(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.MarginHorizontal(30);
        page.MarginVertical(24);
        page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#111827"));
    }

    private void ComposeHeader(IContainer container, string documentTitle)
    {
        container.Column(col =>
        {
            col.Item()
                .Background(_primaryColor)
                .PaddingVertical(10)
                .PaddingHorizontal(14)
                .Row(row =>
                {
                    row.RelativeItem().Column(headerCol =>
                    {
                        headerCol.Item().Text(model.Academy.AcademyName)
                            .FontSize(14)
                            .Bold()
                            .FontColor(Colors.White);

                        headerCol.Item().PaddingTop(2).Text(documentTitle)
                            .FontSize(10)
                            .SemiBold()
                            .FontColor("#F3F4F6");
                    });
                });

            col.Item().Height(3).Background(_secondaryColor);
        });
    }

    private void ComposeFooter(IContainer container, int pageNumber)
    {
        container.BorderTop(1).BorderColor("#D1D5DB").PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text(FormatOrDash(model.Academy.AddressDisplay))
                .FontSize(8)
                .FontColor("#4B5563");

            row.AutoItem().Text($"Página {pageNumber}/4")
                .FontSize(8)
                .SemiBold()
                .FontColor("#4B5563");
        });
    }

    private void ComposePage1(PageDescriptor page)
    {
        ConfigurePage(page);
        page.Header().Element(c => ComposeHeader(c, "FICHA DE CADASTRO"));
        page.Footer().Element(c => ComposeFooter(c, 1));

        page.Content().PaddingVertical(10).Column(col =>
        {
            col.Spacing(8);

            // Personal Data Section
            col.Item().Element(c => SectionHeading(c, "DADOS PESSOAIS"));

            col.Item().Border(1).BorderColor("#D1D5DB").Padding(8).Column(data =>
            {
                data.Spacing(5);

                data.Item().Text(t =>
                {
                    t.Span("Nome Completo: ").Bold();
                    t.Span(model.Student.FullName);
                });

                data.Item().Row(row =>
                {
                    row.RelativeItem(2).Text(t =>
                    {
                        t.Span("CPF: ").Bold();
                        t.Span(FormatOrDash(model.Student.Cpf));
                    });
                    row.RelativeItem(2).Text(t =>
                    {
                        t.Span("Data de Nascimento: ").Bold();
                        t.Span(model.Student.BirthDate.ToString("dd/MM/yyyy", PtBr));
                    });
                    row.RelativeItem(1).Text(t =>
                    {
                        t.Span("Sexo: ").Bold();
                        var mCheck = model.Student.Sex == Sex.M ? "[X]" : "[ ]";
                        var fCheck = model.Student.Sex == Sex.F ? "[X]" : "[ ]";
                        t.Span($"{mCheck} M  {fCheck} F");
                    });
                });

                data.Item().Text(t =>
                {
                    t.Span("Endereço: ").Bold();
                    t.Span(FormatOrDash(model.Student.AddressDisplay));
                });

                data.Item().Row(row =>
                {
                    row.RelativeItem(2).Text(t =>
                    {
                        t.Span("E-Mail: ").Bold();
                        t.Span(FormatOrDash(model.Student.Email));
                    });
                    row.RelativeItem(1).Text(t =>
                    {
                        t.Span("Telefone: ").Bold();
                        t.Span(FormatOrDash(model.Student.Phone));
                    });
                });

                data.Item().Text(t =>
                {
                    t.Span("Data de Matrícula: ").Bold();
                    t.Span(model.Student.EnrollmentDate.ToString("dd/MM/yyyy", PtBr));
                });
            });

            // 12-Modality Grid
            col.Item().Element(c => SectionHeading(c, "MODALIDADES"));

            var selectedSet = new HashSet<string>(
                model.Student.SelectedModalities ?? [],
                StringComparer.OrdinalIgnoreCase);

            var modalityEntries = ModalityCatalog.Defaults
                .Select(name => (
                    Label: name,
                    Checked: selectedSet.Contains(name)))
                .Append((
                    Label: string.IsNullOrWhiteSpace(model.Student.OtherModalityName)
                        ? "Outras"
                        : $"Outras: {model.Student.OtherModalityName}",
                    Checked: !string.IsNullOrWhiteSpace(model.Student.OtherModalityName)))
                .ToList();

            col.Item().Border(1).BorderColor("#D1D5DB").Padding(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                });

                foreach (var entry in modalityEntries)
                {
                    var marker = entry.Checked ? "[X]" : "[ ]";
                    table.Cell().PaddingVertical(2).Text($"{marker} {entry.Label}").FontSize(9);
                }
            });

            // Plan & Payment Section
            col.Item().Element(c => SectionHeading(c, "PLANO E FORMA DE PAGAMENTO"));

            col.Item().Border(1).BorderColor("#D1D5DB").Padding(8).Column(plan =>
            {
                plan.Spacing(4);

                var anual = model.Student.PlanType == PlanType.Anual ? "[X]" : "[ ]";
                var mensal = model.Student.PlanType == PlanType.Mensal ? "[X]" : "[ ]";
                var trimestral = model.Student.PlanType == PlanType.Trimestral ? "[X]" : "[ ]";

                plan.Item().Text(t =>
                {
                    t.Span("Tipo de Plano: ").Bold();
                    t.Span($"{anual} Anual    {mensal} Mensal    {trimestral} Trimestral");
                });

                plan.Item().Text(t =>
                {
                    t.Span("Forma de Pagamento: ").Bold();
                    t.Span(FormatPaymentMethod(model.Student.PaymentMethod));
                });
            });

            // Minor Declaration Block (SRS Section 10 verbatim)
            col.Item().Element(c => SectionHeading(c, "DECLARAÇÃO PARA MENORES DE IDADE"));

            col.Item().Border(1).BorderColor("#D1D5DB").Background("#F9FAFB").Padding(8).Text(BuildMinorDeclarationText())
                .FontSize(9)
                .LineHeight(1.35f);

            // Signature Slots
            col.Item().PaddingTop(10).Element(c => ComposeSignatureRow(c, guardianFirst: true));
        });
    }

    private void ComposePage2(PageDescriptor page)
    {
        ConfigurePage(page);
        page.Header().Element(c => ComposeHeader(c, "QUESTIONÁRIO DE PRONTIDÃO PARA ATIVIDADE FÍSICA (PÁGINA 1/2)"));
        page.Footer().Element(c => ComposeFooter(c, 2));

        var parq = model.Parq;
        bool[] answers =
        [
            parq?.Q1HeartBp ?? false,
            parq?.Q2ChestPain ?? false,
            parq?.Q3Dizziness ?? false,
            parq?.Q4BoneJoint ?? false,
            parq?.Q5ContinuousMedication ?? false
        ];

        page.Content().PaddingVertical(12).Column(col =>
        {
            col.Spacing(10);

            col.Item().Text(
                    "Leia atentamente cada uma das perguntas abaixo e responda com sinceridade, marcando SIM ou NÃO conforme a sua condição atual de saúde (PAR-Q — Lei Estadual RJ nº 6765/2014):")
                .FontSize(9.5f)
                .Italic()
                .FontColor("#374151");

            for (var i = 0; i < ParqQuestionsPage1.Length; i++)
            {
                var question = ParqQuestionsPage1[i];
                var answer = answers[i];
                col.Item().Element(c => ComposeParqQuestionBox(c, question, answer));
            }
        });
    }

    private void ComposePage3(PageDescriptor page)
    {
        ConfigurePage(page);
        page.Header().Element(c => ComposeHeader(c, "QUESTIONÁRIO DE PRONTIDÃO PARA ATIVIDADE FÍSICA (PÁGINA 2/2)"));
        page.Footer().Element(c => ComposeFooter(c, 3));

        var parq = model.Parq;
        bool[] answers =
        [
            parq?.Q6HeartBpTreatment ?? false,
            parq?.Q7SurgeryOrTreatment ?? false,
            parq?.Q8OtherReason ?? false
        ];

        page.Content().PaddingVertical(12).Column(col =>
        {
            col.Spacing(10);

            for (var i = 0; i < ParqQuestionsPage2.Length; i++)
            {
                var question = ParqQuestionsPage2[i];
                var answer = answers[i];
                col.Item().Element(c => ComposeParqQuestionBox(c, question, answer));
            }

            col.Item().PaddingTop(14).Element(ComposeLocationAndDateRow);

            col.Item().PaddingTop(18).Element(c => ComposeSignatureRow(c, guardianFirst: false));
        });
    }

    private void ComposePage4(PageDescriptor page)
    {
        ConfigurePage(page);
        page.Header().Element(c => ComposeHeader(c, "TERMO DE RESPONSABILIDADE PARA PRÁTICA DE ATIVIDADES FÍSICAS E CONSTANTES"));
        page.Footer().Element(c => ComposeFooter(c, 4));

        page.Content().PaddingVertical(10).Column(col =>
        {
            col.Spacing(7);

            col.Item().AlignCenter().Text("LEI Nº 6765 DE 05 DE MAIO DE 2014")
                .FontSize(11)
                .Bold()
                .FontColor(_secondaryColor);

            col.Item().AlignCenter().Text("O GOVERNADOR DO ESTADO DO RIO DE JANEIRO")
                .FontSize(9.5f)
                .SemiBold();

            col.Item().Text("Faço saber que a Assembléia Legislativa do Estado do Rio de Janeiro decreta e eu sanciono a seguinte Lei:")
                .FontSize(9.2f)
                .LineHeight(1.35f);

            col.Item().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(9.2f).LineHeight(1.35f));
                t.Span("Art. 1º ").Bold();
                t.Span("Ficam os estabelecimentos que oferecem atividades físicas, tais como academias de ginástica, clubes esportivos, centros de treinamento e similares, obrigados a exigir dos interessados em sua frequência o preenchimento do Questionário de Prontidão para Atividade Física (PAR-Q), bem como a assinatura do Termo de Responsabilidade para Prática de Atividade Física.");
            });

            col.Item().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(9.2f).LineHeight(1.35f));
                t.Span("Parágrafo único. ").Bold();
                t.Span("Para os menores de idade, o preenchimento do Questionário de Prontidão para Atividade Física (PAR-Q) e a assinatura do Termo de Responsabilidade deverão ser realizados pelos pais ou responsável legal.");
            });

            col.Item().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(9.2f).LineHeight(1.35f));
                t.Span("Art. 2º ").Bold();
                t.Span("Caso todas as respostas ao Questionário de Prontidão para Atividade Física (PAR-Q) sejam negativas, fica dispensada a apresentação de atestado médico para a prática de atividades físicas.");
            });

            col.Item().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(9.2f).LineHeight(1.35f));
                t.Span("Parágrafo único. ").Bold();
                t.Span("Havendo qualquer resposta positiva no Questionário de Prontidão para Atividade Física (PAR-Q), será obrigatória a apresentação de atestado médico autorizando a prática de atividade física, o qual deverá ser arquivado no prontuário do aluno.");
            });

            col.Item().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(9.2f).LineHeight(1.35f));
                t.Span("Art. 3º ").Bold();
                t.Span("Esta Lei entra em vigor na data de sua publicação.");
            });

            col.Item().PaddingTop(6).Border(1).BorderColor("#D1D5DB").Background("#F9FAFB").Padding(8).Text(
                    "Declaro que li, compreendi e estou ciente das disposições da Lei Estadual RJ nº 6765 de 05 de maio de 2014 acima transcrita, assumindo total responsabilidade pelas informações prestadas no Questionário de Prontidão para Atividade Física (PAR-Q) e pela prática de atividades físicas nesta academia.")
                .FontSize(9)
                .LineHeight(1.35f);

            col.Item().PaddingTop(10).Element(ComposeLocationAndDateRow);

            col.Item().PaddingTop(14).Element(c => ComposeSignatureRow(c, guardianFirst: true));
        });
    }

    private void SectionHeading(IContainer container, string title)
    {
        container
            .BorderBottom(1.5f)
            .BorderColor(_primaryColor)
            .PaddingBottom(2)
            .Text(title)
            .FontSize(9.5f)
            .Bold()
            .FontColor(_secondaryColor);
    }

    private void ComposeParqQuestionBox(IContainer container, string questionText, bool isYes)
    {
        var simMarker = isYes ? "[X]" : "[ ]";
        var naoMarker = isYes ? "[ ]" : "[X]";

        container.Border(1).BorderColor("#D1D5DB").Padding(10).Column(col =>
        {
            col.Spacing(6);
            col.Item().Text(questionText).FontSize(9.5f).LineHeight(1.35f);
            col.Item().Text($"{simMarker} SIM        {naoMarker} NÃO")
                .FontSize(9.5f)
                .Bold()
                .FontColor(_secondaryColor);
        });
    }

    private void ComposeLocationAndDateRow(IContainer container)
    {
        var location = string.IsNullOrWhiteSpace(model.Parq?.Location)
            ? "______________________________"
            : model.Parq.Location.Trim();

        var signedDate = model.Parq is not null
            ? DateOnly.FromDateTime(model.Parq.SignedAtUtc)
            : model.Student.EnrollmentDate;

        container.Row(row =>
        {
            row.RelativeItem(2).Text(t =>
            {
                t.Span("Local: ").Bold();
                t.Span(location);
            });

            row.RelativeItem(1).AlignRight().Text(t =>
            {
                t.Span("Data: ").Bold();
                t.Span(signedDate.ToString("dd/MM/yyyy", PtBr));
            });
        });
    }

    private void ComposeSignatureRow(IContainer container, bool guardianFirst)
    {
        container.Row(row =>
        {
            row.Spacing(24);

            if (guardianFirst)
            {
                row.RelativeItem().Element(c => ComposeSignatureSlot(c, "Assinatura do responsável", model.GuardianSignatureBytes));
                row.RelativeItem().Element(c => ComposeSignatureSlot(c, "Assinatura do aluno(a)", model.StudentSignatureBytes));
            }
            else
            {
                row.RelativeItem().Element(c => ComposeSignatureSlot(c, "Assinatura do aluno(a)", model.StudentSignatureBytes));
                row.RelativeItem().Element(c => ComposeSignatureSlot(c, "Assinatura do responsável", model.GuardianSignatureBytes));
            }
        });
    }

    private static void ComposeSignatureSlot(IContainer container, string label, byte[]? signatureBytes)
    {
        container.Column(col =>
        {
            col.Item().Height(42).AlignBottom().AlignCenter().Element(imgContainer =>
            {
                var image = TryLoadImage(signatureBytes);
                if (image is not null)
                {
                    imgContainer.MaxHeight(38).Image(image).FitArea();
                }
            });

            col.Item().BorderTop(1).BorderColor("#374151").PaddingTop(3).AlignCenter().Text(label)
                .FontSize(8.5f)
                .FontColor("#374151");
        });
    }

    private static Image? TryLoadImage(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            return Image.FromBinaryData(bytes);
        }
        catch
        {
            return null;
        }
    }

    private string BuildMinorDeclarationText()
    {
        if (!model.Student.IsMinor)
        {
            return "Eu, ________________________________________, RG __________________, CPF ____________________, "
                + "responsável pelo menor ________________________________________, realizo a matrícula do mesmo nesta academia "
                + "e declaro que o menor está em plena condição física e mental para prática de esportes.";
        }

        var guardianName = string.IsNullOrWhiteSpace(model.Guardian?.FullName)
            ? "________________________________________"
            : model.Guardian.FullName.Trim();
        var guardianRg = string.IsNullOrWhiteSpace(model.Guardian?.Rg)
            ? "__________________"
            : model.Guardian.Rg.Trim();
        var guardianCpf = string.IsNullOrWhiteSpace(model.Guardian?.Cpf)
            ? "____________________"
            : model.Guardian.Cpf.Trim();

        return $"Eu, {guardianName}, RG {guardianRg}, CPF {guardianCpf}, responsável pelo menor {model.Student.FullName}, "
            + "realizo a matrícula do mesmo nesta academia e declaro que o menor está em plena condição física e mental para prática de esportes.";
    }

    private static string FormatOrDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();

    private static string FormatPaymentMethod(PaymentMethodPreference method) =>
        method switch
        {
            PaymentMethodPreference.BoletoBolix => "Boleto / Bolix",
            PaymentMethodPreference.Pix => "Pix",
            PaymentMethodPreference.CreditCardRecurring => "Cartão de Crédito Recorrente",
            PaymentMethodPreference.PosCard => "Cartão Presencial",
            PaymentMethodPreference.Cash => "Dinheiro",
            _ => method.ToString()
        };

    private static string NormalizeHexColor(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        var trimmed = raw.Trim();
        return HexColorRegex().IsMatch(trimmed) ? trimmed : fallback;
    }

    [GeneratedRegex("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex HexColorRegex();
}
