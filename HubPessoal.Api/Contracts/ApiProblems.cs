namespace HubPessoal.Api.Contracts;

public static class ApiProblems
{
    public static IResult BadRequest(string detail) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status400BadRequest, title: "Requisição inválida");

    public static IResult Conflict(string detail) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status409Conflict, title: "Conflito");

    public static IResult ServerError(string? detail = null) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status500InternalServerError, title: "Erro interno do servidor");
}
