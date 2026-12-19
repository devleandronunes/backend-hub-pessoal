using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentValidation;
using HubPessoal.Api.Contracts;
using HubPessoal.Api.Contracts.Folders;
using HubPessoal.Api.Contracts.Notes;
using HubPessoal.Api.Contracts.Routines;
using HubPessoal.Api.Contracts.Schedule;
using HubPessoal.Api.Contracts.Sync;
using HubPessoal.Api.Contracts.Tasks;
using HubPessoal.Api.Filters;
using HubPessoal.Api.Json;
using HubPessoal.Api.Middlewares;
using HubPessoal.Application;
using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Models;
using HubPessoal.Application.Options;
using HubPessoal.Application.Services;
using HubPessoal.Domain.Entities;
using HubPessoal.Infrastructure;
using HubPessoal.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

// Sem isto, as mensagens padrão do FluentValidation seguem a cultura do servidor.
ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");

var builder = WebApplication.CreateBuilder(args);
var port = Environment.GetEnvironmentVariable("PORT");

if (!string.IsNullOrEmpty(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Configuration.AddEnvironmentVariables();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(name: "database");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Cole apenas o token retornado por /auth/login (sem o prefixo \"Bearer \")."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", document, null),
            new List<string>()
        }
    });
});

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new TimeOnlyJsonConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

const string CorsPolicy = "frontend";
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy =>
    policy
    .WithOrigins(
        "http://localhost:3000",
        "https://frontend-hub-pessoal.vercel.app")
    .AllowAnyHeader()
    .AllowAnyMethod());
});

builder.Services.AddApplication();

builder.Services.AddScoped<IValidator<CreateNoteRequest>, CreateNoteRequestValidator>();
builder.Services.AddScoped<IValidator<UpdateNoteRequest>, UpdateNoteRequestValidator>();
builder.Services.AddScoped<IValidator<CreateFolderRequest>, CreateFolderRequestValidator>();
builder.Services.AddScoped<IValidator<RenameFolderRequest>, RenameFolderRequestValidator>();
builder.Services.AddScoped<IValidator<CreateTaskRequest>, CreateTaskRequestValidator>();
builder.Services.AddScoped<IValidator<UpdateTaskRequest>, UpdateTaskRequestValidator>();
builder.Services.AddScoped<IValidator<ChangeTaskStatusRequest>, ChangeTaskStatusRequestValidator>();
builder.Services.AddScoped<IValidator<RoutineRequest>, RoutineRequestValidator>();
builder.Services.AddScoped<IValidator<RoutineItemRequest>, RoutineItemRequestValidator>();
builder.Services.AddScoped<IValidator<ChangeScheduleStatusRequest>, ChangeScheduleStatusRequestValidator>();
builder.Services.AddScoped<IValidator<AddOccurrenceActivityRequest>, AddOccurrenceActivityRequestValidator>();
builder.Services.AddScoped<IValidator<CreateScheduleItemRequest>, CreateScheduleItemRequestValidator>();
builder.Services.AddScoped<IValidator<UpdateScheduleItemRequest>, UpdateScheduleItemRequestValidator>();
builder.Services.AddScoped<IValidator<PreviewScheduleEditRequest>, PreviewScheduleEditRequestValidator>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]
                    ?? throw new InvalidOperationException("Jwt:Key não configurada."))),
        };
    });

builder.Services.AddAuthorization();

builder.Services.Configure<GitOptions>(
    builder.Configuration.GetSection(GitOptions.SectionName));

var app = builder.Build();

app.Services.GetRequiredService<IOptions<GitOptions>>().Value.EnsureConfigured();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(CorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
    .GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    if (!db.Users.Any())
    {
        var seedUsername = app.Configuration["Auth:SeedUsername"]
            ?? throw new InvalidOperationException("Auth:SeedUsername não configurado.");
        var seedPassword = app.Configuration["Auth:SeedPassword"]
            ?? throw new InvalidOperationException("Auth:SeedPassword não configurado.");

        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        db.Users.Add(new User(seedUsername, passwordHasher.Hash(seedPassword)));
        db.SaveChanges();
    }
}

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    using var seedScope = app.Services.CreateScope();
    var seedDb = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
}

// app.MapGet("/", () => "Hub Pessoal API - v1.0.0");
app.MapHealthChecks("/health");

app.MapPost("/auth/login", async (LoginRequest request, AuthService authService) =>
{
    var token = await authService.LoginAsync(request.Username, request.Password);
    return token is null
        ? Results.Unauthorized()
        : Results.Ok(new LoginResponse(token));
}).WithSummary("Autentica um usuário e retorna um token JWT.");

app.MapGet("auth/me", (ClaimsPrincipal user) =>
{
    var username = user.FindFirstValue(JwtRegisteredClaimNames.UniqueName);
    return Results.Ok(new { username });
}).RequireAuthorization().WithSummary("Retorna o usuário autenticado atual.");
// app.MapGet("/erro-teste", () =>
// {
//     throw new InvalidOperationException("Erro de teste do middleware.");
// });

var folders = app.MapGroup("/folders").RequireAuthorization();

folders.MapGet("/", async (NoteFolderService folderService) =>
{
    var allFolders = await folderService.GetAllAsync();
    return Results.Ok(allFolders.Select(FolderResponse.FromEntity));
}).WithSummary("Lista todas as pastas.");

folders.MapPost("/", async (CreateFolderRequest request, NoteFolderService folderService) =>
{
    var (result, folder) = await folderService.CreateAsync(request.Name, request.ParentFolderId);
    return result switch
    {
        CreateFolderResult.Success => Results.Created($"/folders/{folder!.Id}", FolderResponse.FromEntity(folder)),
        CreateFolderResult.ParentNotFound => ApiProblems.BadRequest("folder_parent_not_found", "ParentFolderId não existe."),
        CreateFolderResult.DuplicateName => ApiProblems.Conflict("folder_name_taken", "Já existe uma pasta com esse nome na mesma pasta."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<CreateFolderRequest>>().WithSummary("Cria uma nova pasta.");

folders.MapPut("/{id:guid}", async (Guid id, RenameFolderRequest request, NoteFolderService folderService) =>
{
    var (result, folder) = await folderService.RenameAsync(id, request.Name);
    return result switch
    {
        RenameFolderResult.Success => Results.Ok(FolderResponse.FromEntity(folder!)),
        RenameFolderResult.NotFound => Results.NotFound(),
        RenameFolderResult.DuplicateName => ApiProblems.Conflict("folder_name_taken", "Já existe uma pasta com esse nome na mesma pasta."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<RenameFolderRequest>>().WithSummary("Renomeia uma pasta.");

folders.MapPatch("/{id:guid}/move", async (Guid id, MoveFolderRequest request, NoteFolderService folderService) =>
{
    var result = await folderService.MoveAsync(id, request.ParentFolderId);
    return result switch
    {
        MoveFolderResult.Success => Results.NoContent(),
        MoveFolderResult.NotFound => Results.NotFound(),
        MoveFolderResult.ParentNotFound => ApiProblems.BadRequest("folder_parent_not_found", "ParentFolderId não existe."),
        MoveFolderResult.InvalidParent => ApiProblems.Conflict("folder_invalid_parent", "Não é possível mover uma pasta para dentro dela mesma ou de uma subpasta."),
        MoveFolderResult.DuplicateName => ApiProblems.Conflict("folder_name_taken_in_target", "Já existe uma pasta com esse nome na pasta de destino."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<MoveFolderRequest>>().WithSummary("Move uma pasta para outro pai (ou para a raiz).");

folders.MapDelete("/{id:guid}", async (Guid id, NoteFolderService folderService) =>
{
    var result = await folderService.DeleteAsync(id);
    return result switch
    {
        DeleteFolderResult.Success => Results.NoContent(),
        DeleteFolderResult.NotFound => Results.NotFound(),
        DeleteFolderResult.NotEmpty => ApiProblems.Conflict("folder_not_empty", "A pasta não está vazia. Mova ou apague o conteúdo antes."),
        _ => ApiProblems.ServerError()
    };
}).WithSummary("Remove uma pasta vazia.");

var notes = app.MapGroup("/notes").RequireAuthorization();

notes.MapGet("/", async (NoteService noteService) =>
{
    var allNotes = await noteService.GetAllAsync();
    return Results.Ok(allNotes.Select(NoteResponse.FromEntity));
}).WithSummary("Lista todas as notas.");

notes.MapGet("tree", async (NoteService noteService) =>
{
    var tree = await noteService.GetTreeAsync();
    return Results.Ok(tree);
}).WithSummary("Retorna a árvore de pastas e notas.");

notes.MapGet("/{id:guid}", async (Guid id, NoteService noteService) =>
{
    var note = await noteService.GetByIdAsync(id);
    return note is null ? Results.NotFound() : Results.Ok(NoteResponse.FromEntity(note));
}).WithSummary("Retorna uma nota pelo id.");

notes.MapPost("/", async (CreateNoteRequest request, NoteService noteService) =>
{
    var (result, note) = await noteService.CreateAsync(request.Title, request.ResolveContent()!, request.FolderId, request.Tags ?? new List<string>());
    return result switch
    {
        CreateNoteResult.Success => Results.Created($"/notes/{note!.Id}", NoteResponse.FromEntity(note)),
        CreateNoteResult.FolderNotFound => ApiProblems.BadRequest("note_folder_not_found", "FolderId não existe."),
        CreateNoteResult.DuplicateTitle => ApiProblems.Conflict("note_title_taken", "Já existe uma nota com esse título na mesma pasta."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<CreateNoteRequest>>().WithSummary("Cria uma nova nota.");

notes.MapPut("/{id:guid}", async (Guid id, UpdateNoteRequest request, NoteService noteService) =>
{
    var (result, note) = await noteService.UpdateAsync(id, request.Title, request.ResolveContent()!, request.Tags ?? new List<string>());
    return result switch
    {
        UpdateNoteResult.Success => Results.Ok(NoteResponse.FromEntity(note!)),
        UpdateNoteResult.NotFound => Results.NotFound(),
        UpdateNoteResult.DuplicateTitle => ApiProblems.Conflict("note_title_taken", "Já existe uma nota com esse título na mesma pasta."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<UpdateNoteRequest>>().WithSummary("Atualiza título, conteúdo e tags de uma nota.");

notes.MapPatch("/{id:guid}/move", async (Guid id, MoveNoteRequest request, NoteService noteService) =>
{
    var result = await noteService.MoveAsync(id, request.FolderId);
    return result switch
    {
        MoveNoteResult.Success => Results.NoContent(),
        MoveNoteResult.NotFound => Results.NotFound(),
        MoveNoteResult.FolderNotFound => ApiProblems.BadRequest("note_folder_not_found", "FolderId não existe."),
        MoveNoteResult.DuplicateTitle => ApiProblems.Conflict("note_title_taken_in_target", "Já existe uma nota com esse título na pasta de destino."),
        _ => ApiProblems.ServerError()
    };
}).WithSummary("Move uma nota para outra pasta (ou para a raiz).");

notes.MapDelete("/{id:guid}", async (Guid id, NoteService noteService) =>
{
    var deleted = await noteService.DeleteAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
}).WithSummary("Remove uma nota.");

notes.MapPatch("/{id:guid}/pin", async (Guid id, NoteService noteService) =>
{
    var note = await noteService.TogglePinAsync(id);
    return note is null ? Results.NotFound() : Results.Ok(NoteResponse.FromEntity(note));
}).WithSummary("Fixa ou desafixa uma nota.");

notes.MapPost("/{id:guid}/duplicate", async (Guid id, NoteService noteService) =>
{
    var copy = await noteService.DuplicateAsync(id);
    return copy is null ? Results.NotFound() : Results.Created($"/notes/{copy.Id}", NoteResponse.FromEntity(copy));
}).WithSummary("Duplica uma nota.");

notes.MapGet("/{id:guid}/export", async (Guid id, NoteService noteService) =>
{
    var note = await noteService.GetByIdAsync(id);
    if (note is null)
    {
        return Results.NotFound();
    }

    var bytes = System.Text.Encoding.UTF8.GetBytes(note.Content);
    return Results.File(bytes, "text/markdown", $"{note.Title}.md");
}).WithSummary("Exporta uma nota como arquivo .md.");

var tasks = app.MapGroup("/tasks").RequireAuthorization();

tasks.MapGet("/", async (HubTaskService taskService) =>
{
    var allTasks = await taskService.GetAllAsync();
    return Results.Ok(allTasks.Select(TaskResponse.FromEntity));
}).WithSummary("Lista todas as tarefas.");

tasks.MapGet("/{id:guid}", async (Guid id, HubTaskService taskService) =>
{
    var task = await taskService.GetByIdAsync(id);
    return task is null ? Results.NotFound() : Results.Ok(TaskResponse.FromEntity(task));
}).WithSummary("Retorna uma tarefa pelo id.");

tasks.MapPost("/", async (CreateTaskRequest request, HubTaskService taskService) =>
{
    var (result, task) = await taskService.CreateAsync(request.Title, request.Description ?? string.Empty, request.NoteId);
    return result switch
    {
        CreateHubTaskResult.Success => Results.Created($"/tasks/{task!.Id}", TaskResponse.FromEntity(task)),
        CreateHubTaskResult.NoteNotFound => ApiProblems.BadRequest("task_note_not_found", "NoteId não existe."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<CreateTaskRequest>>().WithSummary("Cria uma nova tarefa.");

tasks.MapPut("/{id:guid}", async (Guid id, UpdateTaskRequest request, HubTaskService taskService) =>
{
    var (result, task) = await taskService.UpdateAsync(id, request.Title, request.Description ?? string.Empty, request.NoteId);
    return result switch
    {
        UpdateHubTaskResult.Success => Results.Ok(TaskResponse.FromEntity(task!)),
        UpdateHubTaskResult.NotFound => Results.NotFound(),
        UpdateHubTaskResult.NoteNotFound => ApiProblems.BadRequest("task_note_not_found", "NoteId não existe."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<UpdateTaskRequest>>().WithSummary("Atualiza título, descrição e nota vinculada de uma tarefa.");

tasks.MapPatch("/{id:guid}/status", async (Guid id, ChangeTaskStatusRequest request, HubTaskService taskService) =>
{
    var status = Enum.Parse<HubTaskStatus>(request.Status, ignoreCase: true);
    var task = await taskService.ChangeStatusAsync(id, status);
    return task is null ? Results.NotFound() : Results.Ok(TaskResponse.FromEntity(task));
}).AddEndpointFilter<ValidationFilter<ChangeTaskStatusRequest>>().WithSummary("Troca o status de uma tarefa.");

tasks.MapDelete("/{id:guid}", async (Guid id, HubTaskService taskService) =>
{
    var deleted = await taskService.DeleteAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
}).WithSummary("Remove uma tarefa.");

var routines = app.MapGroup("/routines").RequireAuthorization();

routines.MapGet("/", async (RoutineService routineService, IOccurrenceRepository occurrenceRepository) =>
{
    var allRoutines = await routineService.GetAllAsync();
    var counts = await occurrenceRepository.CountByRoutinesAsync(allRoutines.Select(r => r.Id).ToList());
    return Results.Ok(allRoutines.Select(r => RoutineResponse.FromEntity(r, counts.GetValueOrDefault(r.Id))));
}).WithSummary("Lista as rotinas, da mais recente para a mais antiga.");

routines.MapGet("/{id:guid}", async (Guid id, RoutineService routineService, IOccurrenceRepository occurrenceRepository) =>
{
    var routine = await routineService.GetByIdAsync(id);
    if (routine is null)
    {
        return Results.NotFound();
    }

    var counts = await occurrenceRepository.CountByRoutinesAsync([routine.Id]);
    return Results.Ok(RoutineDetailResponse.FromEntity(routine, counts.GetValueOrDefault(routine.Id)));
}).WithSummary("Retorna uma rotina com seus itens e atividades-modelo.");

routines.MapPost("/", async (RoutineRequest request, RoutineService routineService) =>
{
    var (result, routine) = await routineService.CreateAsync(request.Name, request.StartDate, request.EndDate);
    return result switch
    {
        CreateRoutineResult.Success => Results.Created($"/routines/{routine!.Id}", RoutineResponse.FromEntity(routine, 0)),
        CreateRoutineResult.Overlap => ApiProblems.BadRequest("routine_overlap", "O período informado se sobrepõe a outra rotina."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<RoutineRequest>>().WithSummary("Cria uma rotina com vigência.");

routines.MapPut("/{id:guid}", async (Guid id, RoutineRequest request, RoutineService routineService, IOccurrenceRepository occurrenceRepository) =>
{
    var (result, routine) = await routineService.UpdateAsync(id, request.Name, request.StartDate, request.EndDate);
    var counts = routine is null ? [] : await occurrenceRepository.CountByRoutinesAsync([routine.Id]);
    return result switch
    {
        UpdateRoutineResult.Success => Results.Ok(RoutineResponse.FromEntity(routine!, counts.GetValueOrDefault(routine!.Id))),
        UpdateRoutineResult.NotFound => Results.NotFound(),
        UpdateRoutineResult.Overlap => ApiProblems.BadRequest("routine_overlap", "O período informado se sobrepõe a outra rotina."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<RoutineRequest>>().WithSummary("Atualiza nome e vigência de uma rotina.");

routines.MapPost("/{id:guid}/duplicate", async (Guid id, RoutineRequest request, RoutineService routineService) =>
{
    var (result, copy) = await routineService.DuplicateAsync(id, request.Name, request.StartDate, request.EndDate);
    return result switch
    {
        DuplicateRoutineResult.Success => Results.Created($"/routines/{copy!.Id}", RoutineDetailResponse.FromEntity(copy, 0)),
        DuplicateRoutineResult.NotFound => Results.NotFound(),
        DuplicateRoutineResult.Overlap => ApiProblems.BadRequest("routine_overlap", "O período informado se sobrepõe a outra rotina."),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<RoutineRequest>>().WithSummary("Duplica uma rotina com itens e atividades-modelo.");

routines.MapDelete("/{id:guid}", async (Guid id, RoutineService routineService) =>
{
    var deleted = await routineService.DeleteAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
}).WithSummary("Remove uma rotina, seus itens e atividades-modelo.");

routines.MapPost("/{id:guid}/items", async (Guid id, RoutineItemRequest request, RoutineService routineService) =>
{
    var (result, item) = await routineService.CreateItemAsync(id, request.ToInput());
    return result switch
    {
        CreateRoutineItemResult.Success => Results.Created($"/routines/{id}", RoutineItemResponse.FromEntity(item!)),
        CreateRoutineItemResult.RoutineNotFound => Results.NotFound(),
        _ => ApiProblems.ServerError()
    };
}).AddEndpointFilter<ValidationFilter<RoutineItemRequest>>().WithSummary("Cria um item na rotina.");

var routineItems = app.MapGroup("/routine-items").RequireAuthorization();

routineItems.MapPut("/{id:guid}", async (Guid id, RoutineItemRequest request, RoutineService routineService) =>
{
    var item = await routineService.UpdateItemAsync(id, request.ToInput());
    return item is null ? Results.NotFound() : Results.Ok(RoutineItemResponse.FromEntity(item));
}).AddEndpointFilter<ValidationFilter<RoutineItemRequest>>().WithSummary("Atualiza um item da rotina e suas atividades-modelo.");

routineItems.MapDelete("/{id:guid}", async (Guid id, RoutineService routineService) =>
{
    var deleted = await routineService.DeleteItemAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
}).WithSummary("Remove um item da rotina.");

static IResult ScheduleOutcome(
    ScheduleOperationResult result,
    ScheduleItemView? item,
    Func<ScheduleItemResponse, IResult> onSuccess) =>
    result switch
    {
        ScheduleOperationResult.Success => onSuccess(ScheduleItemResponse.FromView(item!)),
        ScheduleOperationResult.ItemNotFound => Results.NotFound(),
        ScheduleOperationResult.ActivityNotFound => Results.NotFound(),
        ScheduleOperationResult.TaskNotFound => ApiProblems.BadRequest("occurrence_task_not_found", "TaskId não existe."),
        ScheduleOperationResult.NotAllowedForKind => ApiProblems.BadRequest("occurrence_kind_mismatch", "A operação não vale para o tipo deste item."),
        _ => ApiProblems.ServerError()
    };

static IResult ScheduleEditFailure(ScheduleEditResult result) =>
    result switch
    {
        ScheduleEditResult.NoActiveRoutine => ApiProblems.BadRequest("no_active_routine", "Não há rotina vigente na data informada."),
        ScheduleEditResult.ItemNotFound => Results.NotFound(),
        ScheduleEditResult.TaskNotFound => ApiProblems.BadRequest("occurrence_task_not_found", "TaskId não existe."),
        ScheduleEditResult.TaskNotAllowedForKind => ApiProblems.BadRequest("task_not_allowed_for_kind", "Somente itens do tipo Task aceitam tarefa."),
        ScheduleEditResult.DaysNotEditableForOneDay => ApiProblems.BadRequest("days_not_editable_for_one_day", "Os dias da semana não mudam em Só este dia."),
        ScheduleEditResult.KindNotEditableForOneDay => ApiProblems.BadRequest("kind_not_editable_for_one_day", "O tipo do item não muda em Só este dia."),
        ScheduleEditResult.ActivitiesNotEditableForOneDay => ApiProblems.BadRequest("activities_not_editable_for_one_day", "As atividades-modelo não mudam em Só este dia."),
        ScheduleEditResult.OneOffRequiresOnlyThisDay => ApiProblems.BadRequest("one_off_requires_only_this_day", "Um item avulso só aceita o escopo Só este dia."),
        _ => ApiProblems.ServerError()
    };

static async Task<ScheduleDayResponse> ResolveDayAsync(DateOnly date, ScheduleService scheduleService) =>
    ScheduleDayResponse.FromView((await scheduleService.GetWindowAsync(date, date)).Single());

var schedule = app.MapGroup("/schedule").RequireAuthorization();

schedule.MapGet("/", async (DateOnly? from, DateOnly? to, ScheduleService scheduleService) =>
{
    if (from is null || to is null || !ScheduleService.IsValidWindow(from.Value, to.Value))
    {
        return ApiProblems.BadRequest("schedule_invalid_window", "Informe from e to no formato AAAA-MM-DD, com from até to e no máximo 31 dias.");
    }

    var days = await scheduleService.GetWindowAsync(from.Value, to.Value);
    return Results.Ok(ScheduleResponse.FromViews(days));
}).WithSummary("Retorna a semana resolvida: os itens da rotina vigente com as alterações de cada dia.");

schedule.MapPatch("/{date}/items/{itemId:guid}/status", async (DateOnly date, Guid itemId, ChangeScheduleStatusRequest request, ScheduleService scheduleService) =>
{
    var status = Enum.Parse<HubTaskStatus>(request.Status, ignoreCase: true);
    var (result, item) = await scheduleService.ChangeStatusAsync(date, itemId, status);
    return ScheduleOutcome(result, item, body => Results.Ok(body));
}).AddEndpointFilter<ValidationFilter<ChangeScheduleStatusRequest>>().WithSummary("Troca o status da ocorrência de um item em um dia.");

schedule.MapPut("/{date}/items/{itemId:guid}/task", async (DateOnly date, Guid itemId, SetOccurrenceTaskRequest request, ScheduleService scheduleService) =>
{
    var (result, item) = await scheduleService.SetTaskAsync(date, itemId, request.TaskId);
    return ScheduleOutcome(result, item, body => Results.Ok(body));
}).WithSummary("Escolhe (ou remove) a tarefa de um item em um dia.");

schedule.MapPatch("/{date}/items/{itemId:guid}/activities/{activityId:guid}", async (DateOnly date, Guid itemId, Guid activityId, SetActivityDoneRequest request, ScheduleService scheduleService) =>
{
    var (result, item) = await scheduleService.SetActivityDoneAsync(date, itemId, activityId, request.IsDone);
    return ScheduleOutcome(result, item, body => Results.Ok(body));
}).WithSummary("Marca ou desmarca uma atividade de um item em um dia.");

schedule.MapPost("/{date}/items/{itemId:guid}/activities", async (DateOnly date, Guid itemId, AddOccurrenceActivityRequest request, ScheduleService scheduleService) =>
{
    var (result, item) = await scheduleService.AddActivityAsync(date, itemId, request.Title);
    return ScheduleOutcome(result, item, body => Results.Created($"/schedule/{date:yyyy-MM-dd}/items/{itemId}", body));
}).AddEndpointFilter<ValidationFilter<AddOccurrenceActivityRequest>>().WithSummary("Adiciona uma atividade extra a um item em um dia.");

schedule.MapPost("/items", async (CreateScheduleItemRequest request, ScheduleEditService editService, ScheduleService scheduleService) =>
{
    var outcome = await editService.ExecuteAsync(request.ToCommand());
    if (outcome.Result != ScheduleEditResult.Success)
    {
        return ScheduleEditFailure(outcome.Result);
    }

    var day = await ResolveDayAsync(request.Date, scheduleService);
    return Results.Created($"/schedule?from={request.Date:yyyy-MM-dd}&to={request.Date:yyyy-MM-dd}", day);
}).AddEndpointFilter<ValidationFilter<CreateScheduleItemRequest>>().WithSummary("Cria um item escolhendo onde a mudança vale: só este dia, deste dia em diante ou toda a rotina.");

schedule.MapPut("/{date}/items/{itemId:guid}", async (DateOnly date, Guid itemId, UpdateScheduleItemRequest request, ScheduleEditService editService, ScheduleService scheduleService) =>
{
    var outcome = await editService.ExecuteAsync(request.ToCommand(date, itemId));
    if (outcome.Result != ScheduleEditResult.Success)
    {
        return ScheduleEditFailure(outcome.Result);
    }

    return Results.Ok(await ResolveDayAsync(date, scheduleService));
}).AddEndpointFilter<ValidationFilter<UpdateScheduleItemRequest>>().WithSummary("Edita um item escolhendo onde a mudança vale: só este dia, deste dia em diante ou toda a rotina.");

schedule.MapDelete("/{date}/items/{itemId:guid}", async (DateOnly date, Guid itemId, string? scope, string? newRoutineName, ScheduleEditService editService) =>
{
    if (!ScheduleEditRules.IsScope(scope))
    {
        return ApiProblems.BadRequest("schedule_invalid_scope", "O escopo deve ser OnlyThisDay, FromThisDay ou WholeRoutine.");
    }

    var command = new ScheduleEditCommand(
        ScheduleEditAction.Delete,
        date,
        Enum.Parse<ScheduleEditScope>(scope!, ignoreCase: true),
        itemId,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        newRoutineName);
    var outcome = await editService.ExecuteAsync(command);
    return outcome.Result == ScheduleEditResult.Success ? Results.NoContent() : ScheduleEditFailure(outcome.Result);
}).WithSummary("Remove um item escolhendo onde a mudança vale: só este dia, deste dia em diante ou toda a rotina.");

schedule.MapPost("/preview", async (PreviewScheduleEditRequest request, ScheduleEditService editService) =>
{
    var outcome = await editService.ExecuteAsync(request.ToCommand(), dryRun: true);
    return outcome.Result == ScheduleEditResult.Success
        ? Results.Ok(ScheduleEditSummaryResponse.FromSummary(outcome.Summary!))
        : ScheduleEditFailure(outcome.Result);
}).AddEndpointFilter<ValidationFilter<PreviewScheduleEditRequest>>().WithSummary("Mostra o que a mudança faria, sem gravar nada.");

var occurrences = app.MapGroup("/occurrences").RequireAuthorization();

occurrences.MapDelete("/{id:guid}/activities/{activityId:guid}", async (Guid id, Guid activityId, ScheduleService scheduleService) =>
{
    var removed = await scheduleService.RemoveActivityAsync(id, activityId);
    return removed ? Results.NoContent() : Results.NotFound();
}).WithSummary("Remove uma atividade de uma ocorrência.");

var sync = app.MapGroup("/sync").RequireAuthorization();

sync.MapGet("/status", async (SyncService syncService) =>
{
    var plan = await syncService.PreviewAsync();
    return Results.Ok(new SyncStatusResponse(
        plan.State.ToString(), plan.FilesChanged, plan.IncomingCommits));
}).WithSummary("Retorna um resumo rápido do estado de sincronização.");

sync.MapPost("/preview", async (SyncService syncService) =>
{
    var plan = await syncService.PreviewAsync();
    return Results.Ok(SyncPlanResponse.FromPlan(plan));
}).WithSummary("Calcula o plano de sincronização (o que seria enviado/recebido).");

sync.MapPost("/apply", async (ApplySyncRequest request, SyncService syncService) =>
{
    var outcome = await syncService.ApplyAsync(request.Fingerprint);

    return outcome.Result switch
    {
        SyncApplyResult.Success => Results.Ok(new { commitHash = outcome.CommitHash }),
        SyncApplyResult.NothingToDo => Results.NoContent(),
        SyncApplyResult.PlanExpired => Results.Conflict(
            new ApplySyncErrorResponse("PlanExpired", outcome.Detail ?? string.Empty)),
        SyncApplyResult.Conflict => Results.Conflict(
            new ApplySyncErrorResponse("Conflict", outcome.Detail ?? string.Empty)),
        SyncApplyResult.GitFailure => ApiProblems.ServerError(outcome.Detail),
        _ => ApiProblems.ServerError()
    };
}).WithSummary("Aplica a sincronização: commit, pull e push no repositório de notas.");

sync.MapGet("/history", async (ISyncCommitRepository commitRepository) =>
{
    var commits = await commitRepository.GetRecentAsync(50);

    return Results.Ok(commits.Select(c => new SyncCommitSummaryResponse(
        c.CommitHash, c.Message, c.CommittedAt, c.FilesChanged, c.Insertions, c.Deletions)));
}).WithSummary("Lista os commits de sincronização mais recentes.");

sync.MapGet("/history/{hash}", async (string hash, ISyncCommitRepository commitRepository) =>
{
    var commit = await commitRepository.GetByHashAsync(hash);
    return commit is null ? Results.NotFound() : Results.Ok(SyncCommitDetailResponse.FromEntity(commit));
}).WithSummary("Retorna o detalhe de um commit de sincronização, incluindo os arquivos alterados.");

app.Run();

public partial class Program { }
