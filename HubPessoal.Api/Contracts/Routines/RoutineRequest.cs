namespace HubPessoal.Api.Contracts.Routines;

public record RoutineRequest(string Name, DateOnly StartDate, DateOnly? EndDate);
