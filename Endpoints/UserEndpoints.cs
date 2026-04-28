using System.Collections.Concurrent;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;

namespace UserManagementAPI.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        // In-memory users store
        var users = new ConcurrentDictionary<int, User>();
        var nextId = 0;

        static bool TryValidateModelLocal(object model, out ProblemDetails problem)
        {
            var results = new List<ValidationResult>();
            var context = new ValidationContext(model);
            if (Validator.TryValidateObject(model, context, results, true))
            {
                problem = null;
                return true;
            }

            var errorDict = new Dictionary<string, string[]>();
            foreach (var r in results)
            {
                var key = r.MemberNames.FirstOrDefault() ?? string.Empty;
                if (!errorDict.TryGetValue(key, out var arr))
                {
                    errorDict[key] = new[] { r.ErrorMessage ?? string.Empty };
                }
                else
                {
                    errorDict[key] = arr.Concat(new[] { r.ErrorMessage ?? string.Empty }).ToArray();
                }
            }

            var vpd = new ValidationProblemDetails(errorDict)
            {
                Title = "One or more validation errors occurred.",
                Status = StatusCodes.Status400BadRequest
            };

            problem = vpd;
            return false;
        }

        var logger = app.Logger;

        app.MapGet("/users", () =>
        {
            var list = users.Select(kv => new { Id = kv.Key, kv.Value.Name, kv.Value.Age, kv.Value.Email }).ToList();
            return Results.Ok(list);
        })
        .WithName("GetUsers")
        .WithTags("Users")
        .Produces<IEnumerable<object>>(StatusCodes.Status200OK);

        app.MapGet("/users/{id:int}", (int id) =>
        {
            if (users.TryGetValue(id, out var user))
                return Results.Ok(new { Id = id, user.Name, user.Age, user.Email });
            return Results.NotFound();
        })
        .WithName("GetUserById")
        .WithTags("Users")
        .Produces<object>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        app.MapPost("/users", (User user) =>
        {
            if (!TryValidateModelLocal(user, out var problem))
            {
                logger.LogWarning("Validation failed while creating user: {Errors}", problem);
                var vpd = (ValidationProblemDetails)problem;
                return Results.ValidationProblem(vpd.Errors);
            }

            var id = Interlocked.Increment(ref nextId);
            users[id] = user;
            logger.LogInformation("User created with id {Id}", id);
            return Results.Created($"/users/{id}", new { Id = id, user.Name, user.Age, user.Email });
        })
        .WithName("CreateUser")
        .WithTags("Users")
        .Accepts<User>("application/json")
        .Produces<object>(StatusCodes.Status201Created);

        app.MapPut("/users/{id:int}", (int id, User updated) =>
        {
            if (!users.ContainsKey(id))
                return Results.NotFound();

            if (!TryValidateModelLocal(updated, out var problem))
            {
                logger.LogWarning("Validation failed while updating user {Id}: {Errors}", id, problem);
                var vpd = (ValidationProblemDetails)problem;
                return Results.ValidationProblem(vpd.Errors);
            }

            users[id] = updated;
            logger.LogInformation("User {Id} updated", id);
            return Results.NoContent();
        })
        .WithName("UpdateUser")
        .WithTags("Users")
        .Accepts<User>("application/json")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        app.MapDelete("/users/{id:int}", (int id) =>
        {
            if (!users.TryRemove(id, out _))
                return Results.NotFound();
            return Results.NoContent();
        })
        .WithName("DeleteUser")
        .WithTags("Users")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }
}
