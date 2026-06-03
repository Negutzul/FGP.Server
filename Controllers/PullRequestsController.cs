using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FGP.Server.Data;
using FGP.Server.Models;

namespace FGP.Server.Controllers;

[ApiController]
[Route("api/[controller]")] // URL: /api/PullRequests
public class PullRequestsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly GitService _gitService;

    // Inject the Database Manager
    public PullRequestsController(AppDbContext db, GitService gitService)
    {
        _db = db;
        _gitService = gitService;
    }

    // POST: api/PullRequests
    [HttpPost]
    public IActionResult CreatePr([FromBody] CreatePrRequest request)
    {
        // 1. Convert the "Input Form" into a real Database Object
        var newPr = new PullRequest
        {
            RepoName = request.RepoName,
            Title = request.Title,
            Description = request.Description,
            SourceBranch = request.SourceBranch,
            TargetBranch = request.TargetBranch,
            IsOpen = true,
            CreatedBy = request.CreatedBy ?? "Anonymous"
        };

        // 2. Add it to the "Spreadsheet" (in memory)
        _db.PullRequests.Add(newPr);

        // 3. Save changes to the actual file (app.db)
        _db.SaveChanges();

        // 4. Return the result with the new ID
        return Ok(newPr);
    }

    [HttpPost("{id}/merge")]
    public IActionResult MergePr(int id, [FromBody] MergePrRequest? request)
    {
        // 1. Find the PR in the Database
        var pr = _db.PullRequests.Find(id);
        if (pr == null) return NotFound("PR not found");

        if (!pr.IsOpen) return BadRequest("This PR is already closed/merged.");

        var mergedBy = request?.MergedBy ?? "Anonymous";

        try 
        {
            // 2. Perform the actual Git Merge
            var message = _gitService.MergeBranches(pr.RepoName, pr.SourceBranch, pr.TargetBranch, mergedBy);

            // 3. Update the Database Status
            pr.IsOpen = false;
            pr.MergedBy = mergedBy;
            _db.SaveChanges();

            return Ok(new { Message = message, PrId = id });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("This PR was already merged by another user.");
        }
        catch (Exception ex)
        {
            return BadRequest($"Merge Failed: {ex.Message}");
        }
    }

    // GET: api/PullRequests
    [HttpGet]
    public IActionResult GetAllPrs()
    {
        // Return the whole list
        return Ok(_db.PullRequests.ToList());
    }

    // POST: api/PullRequests/{id}/comments
    [HttpPost("{id}/comments")]
    public IActionResult AddComment(int id, [FromBody] CreateCommentRequest request)
    {
        var pr = _db.PullRequests.Find(id);
        if (pr == null) return NotFound("PR not found");

        var comment = new PrComment
        {
            PullRequestId = id,
            Author = request.Author,
            Body = request.Body,
            CreatedAt = DateTime.UtcNow
        };

        _db.PrComments.Add(comment);
        _db.SaveChanges();

        return Ok(comment);
    }

    // GET: api/PullRequests/{id}/comments
    [HttpGet("{id}/comments")]
    public IActionResult GetComments(int id)
    {
        var pr = _db.PullRequests.Find(id);
        if (pr == null) return NotFound("PR not found");

        var comments = _db.PrComments
            .Where(c => c.PullRequestId == id)
            .OrderBy(c => c.CreatedAt)
            .ToList();

        return Ok(comments);
    }
}

public record MergePrRequest(string MergedBy);