namespace HubPessoal.Api.Contracts;

public static class ApiProblems
{
    public static IResult BadRequest(string code, string detail) =>
        Problem(StatusCodes.Status400BadRequest, "Requisição inválida", code, detail);

    public static IResult Conflict(string code, string detail) =>
        Problem(StatusCodes.Status409Conflict, "Conflito", code, detail);

    public static IResult ServerError(string? detail = null) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status500InternalServerError, title: "Erro interno do servidor");

    // O frontend usa o `code` para mostrar a mensagem no idioma escolhido.
    private static IResult Problem(int statusCode, string title, string code, string detail) =>
        Results.Problem(
            detail: detail,
            statusCode: statusCode,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
