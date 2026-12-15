namespace HubPessoal.Api.Contracts;

public static class ApiProblems
{
    public static IResult BadRequest(string code, string detail) =>
        Problem(StatusCodes.Status400BadRequest, code, detail);

    public static IResult Conflict(string code, string detail) =>
        Problem(StatusCodes.Status409Conflict, code, detail);

    // O texto vai em inglês; o frontend usa o `code` para mostrar a mensagem no idioma escolhido.
    private static IResult Problem(int statusCode, string code, string detail) =>
        Results.Problem(
            detail: detail,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
