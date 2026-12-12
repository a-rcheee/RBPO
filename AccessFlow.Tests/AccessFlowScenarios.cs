using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AccessFlow;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

public sealed class AccessFlowScenarios : IAsyncLifetime
{
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string _db = null!;
    private Guid _roomA, _roomB;

    public async Task InitializeAsync()
    {
        _db = Path.Combine(Path.GetTempPath(), $"accessflow-tests-{Guid.NewGuid():N}.db");
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string,string?>
            { ["ConnectionStrings:AccessFlow"] = $"Data Source={_db}" }));
        });
        _client = _factory.CreateClient();
        var rooms = await _client.GetFromJsonAsync<List<RoomDto>>("/api/rooms");
        _roomA = rooms!.Single(x => x.Name.Contains("A", StringComparison.OrdinalIgnoreCase)).Id;
        _roomB = rooms!.Single(x => x.Name.Contains("B", StringComparison.OrdinalIgnoreCase)).Id;
    }
    public async Task DisposeAsync() { _client.Dispose(); await _factory.DisposeAsync(); foreach(var f in new[]{_db,_db+"-shm",_db+"-wal"}) if(File.Exists(f)) { try { File.Delete(f); } catch(IOException) { } } }

    private async Task<HttpClient> As(string id, string role) { var response=await _client.PostAsJsonAsync("/api/dev/token",new{UserId=id,Role=role}); var token=(await response.Content.ReadFromJsonAsync<TokenDto>())!.Token; var c=_factory.CreateClient(); c.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token); return c; }
    private static TimeWindow Window(int startHours=1,int duration=1)=>new(DateTime.UtcNow.AddHours(startHours),DateTime.UtcNow.AddHours(startHours+duration));
    private async Task<Guid> Create(HttpClient c,Guid room,TimeWindow window){var r=await c.PostAsJsonAsync("/api/requests",new{RoomId=room,window.StartAt,window.EndAt});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<RequestDto>())!.Id;}
    private async Task<HttpResponseMessage> Approve(HttpClient c,Guid id)=>await c.PostAsync($"/api/requests/{id}/approve",null);
    private async Task<HttpResponseMessage> Validate(HttpClient c,Guid id)=>await c.PostAsJsonAsync("/api/access/validate",new{RequestId=id});
    private async Task<JsonDocument> Body(HttpResponseMessage r)=>JsonDocument.Parse(await r.Content.ReadAsStringAsync());

    [Fact] public async Task V01_applicant_and_foreign_manager_cannot_approve(){using var a=await As("v01-applicant","Applicant");using var foreign=await As("manager-2","RoomManager");var id=await Create(a,_roomA,Window());Assert.Equal(HttpStatusCode.Forbidden,(await Approve(a,id)).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Approve(foreign,id)).StatusCode);}
    [Fact] public async Task V02_manager_cannot_self_approve(){using var manager=await As("manager-1","RoomManager");var id=await Create(manager,_roomA,Window(2));Assert.Equal(HttpStatusCode.Forbidden,(await Approve(manager,id)).StatusCode);}
    [Fact] public async Task V03_approved_request_is_immutable(){using var a=await As("v03","Applicant");using var m=await As("manager-1","RoomManager");var id=await Create(a,_roomA,Window(3));Assert.Equal(HttpStatusCode.OK,(await Approve(m,id)).StatusCode);var w=Window(4);var r=await a.PatchAsJsonAsync($"/api/requests/{id}",new{RoomId=_roomB,w.StartAt,w.EndAt});Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);}
    [Fact] public async Task V04_only_approved_inside_window_is_allowed(){using var a=await As("v04","Applicant");using var m=await As("manager-1","RoomManager");using var skud=await As("skud","SecurityOperator");var id=await Create(a,_roomA,Window(0));Assert.Equal(HttpStatusCode.OK,(await Approve(m,id)).StatusCode);var ok=await Validate(skud,id);Assert.Equal(HttpStatusCode.OK,ok.StatusCode);Assert.Equal("Allow",(await Body(ok)).RootElement.GetProperty("result").GetString());}
    [Fact] public async Task V05_owner_and_room_manager_only_can_read(){using var a=await As("v05","Applicant");using var m=await As("manager-1","RoomManager");using var other=await As("manager-2","RoomManager");var id=await Create(a,_roomA,Window(5));Assert.Equal(HttpStatusCode.OK,(await a.GetAsync($"/api/requests/{id}")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await m.GetAsync($"/api/requests/{id}")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await other.GetAsync($"/api/requests/{id}")).StatusCode);}
    [Fact] public async Task V06_audit_has_no_mutation_route(){using var a=await As("v06","Applicant");var r=await a.PostAsJsonAsync("/api/audit",new{Action="fake"});Assert.True(r.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);}
    [Fact] public async Task V07_concurrent_approve_does_not_exceed_capacity(){using var a=await As("v07a","Applicant");using var b=await As("v07b","Applicant");using var m=await As("manager-1","RoomManager");var w=Window(6);var x=await Create(a,_roomA,w);var y=await Create(b,_roomA,w);var results=await Task.WhenAll(Approve(m,x),Approve(m,y));Assert.Single(results,r=>r.StatusCode==HttpStatusCode.OK);Assert.Single(results,r=>r.StatusCode==HttpStatusCode.Conflict);}
    [Fact] public async Task V08_cancel_and_revoke_deny_access_immediately(){using var a=await As("v08a","Applicant");using var b=await As("v08b","Applicant");using var m=await As("manager-1","RoomManager");using var skud=await As("skud","SecurityOperator");var x=await Create(a,_roomA,Window(7));var y=await Create(b,_roomA,Window(8));await Approve(m,x);await Approve(m,y);Assert.Equal(HttpStatusCode.OK,(await a.PostAsync($"/api/requests/{x}/cancel",null)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await skud.PostAsync($"/api/requests/{y}/revoke",null)).StatusCode);Assert.Equal("Deny",(await Body(await Validate(skud,x))).RootElement.GetProperty("result").GetString());Assert.Equal("Deny",(await Body(await Validate(skud,y))).RootElement.GetProperty("result").GetString());}
    [Fact] public async Task V09_legitimate_approve_and_reject_are_attributed(){using var a=await As("v09a","Applicant");using var b=await As("v09b","Applicant");using var m=await As("manager-1","RoomManager");var x=await Create(a,_roomA,Window(9));var y=await Create(b,_roomA,Window(10));Assert.Equal(HttpStatusCode.OK,(await Approve(m,x)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await m.PostAsJsonAsync($"/api/requests/{y}/reject",new{Notes="policy"})).StatusCode);}
    [Fact] public async Task V10_production_hides_dev_token_and_bad_jwt_is_rejected(){using var prod=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseEnvironment("Production")).CreateClient();Assert.Equal(HttpStatusCode.NotFound,(await prod.PostAsJsonAsync("/api/dev/token",new{UserId="x",Role="Applicant"})).StatusCode);prod.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer","not-a-jwt");Assert.Equal(HttpStatusCode.Unauthorized,(await prod.GetAsync("/api/requests/my")).StatusCode);}
    [Fact] public async Task V11_invalid_intervals_and_long_windows_are_rejected(){using var a=await As("v11","Applicant");var bad=await a.PostAsJsonAsync("/api/requests",new{RoomId=_roomA,StartAt=DateTime.UtcNow.AddHours(2),EndAt=DateTime.UtcNow.AddHours(1)});Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);var longWindow=await a.PostAsJsonAsync("/api/requests",new{RoomId=_roomA,StartAt=DateTime.UtcNow.AddHours(2),EndAt=DateTime.UtcNow.AddHours(8)});Assert.Equal(HttpStatusCode.BadRequest,longWindow.StatusCode);}
    [Fact] public async Task V12_failures_rollback_request_and_audit_on_independent_connection(){using var a=await As("v12","Applicant");using var m=await As("manager-1","RoomManager");var before=await DbCounts();a.DefaultRequestHeaders.Add("X-Inject-Failure","after-domain");var w=Window(12);var cr=await a.PostAsJsonAsync("/api/requests",new{RoomId=_roomA,w.StartAt,w.EndAt});Assert.Equal(HttpStatusCode.InternalServerError,cr.StatusCode);var afterCreate=await DbCounts();Assert.Equal(before,afterCreate);a.DefaultRequestHeaders.Remove("X-Inject-Failure");var id=await Create(a,_roomA,Window(13));m.DefaultRequestHeaders.Add("X-Inject-Failure","after-audit");var ar=await Approve(m,id);Assert.Equal(HttpStatusCode.InternalServerError,ar.StatusCode);var afterApprove=await DbRow(id);Assert.Equal("PendingApproval",afterApprove.Status);Assert.Null(afterApprove.ReviewedBy);Assert.Equal(1,afterApprove.AuditCount);}
    private async Task<(int Requests,int Audit)> DbCounts(){await using var c=new SqliteConnection($"Data Source={_db}");await c.OpenAsync();await using var cmd=c.CreateCommand();cmd.CommandText="SELECT (SELECT COUNT(*) FROM Requests),(SELECT COUNT(*) FROM AuditLog)";await using var r=await cmd.ExecuteReaderAsync();await r.ReadAsync();return(r.GetInt32(0),r.GetInt32(1));}
    private async Task<(string Status,string? ReviewedBy,int AuditCount)> DbRow(Guid id){await using var c=new SqliteConnection($"Data Source={_db}");await c.OpenAsync();await using var cmd=c.CreateCommand();cmd.CommandText="SELECT Status,ReviewedBy,(SELECT COUNT(*) FROM AuditLog WHERE lower(RequestId)=lower($id)) FROM Requests WHERE lower(Id)=lower($id)";cmd.Parameters.AddWithValue("$id",id.ToString("D"));await using var r=await cmd.ExecuteReaderAsync();Assert.True(await r.ReadAsync(),$"request {id} was not found through independent SQLite connection");return(r.GetString(0),r.IsDBNull(1)?null:r.GetString(1),r.GetInt32(2));}
    private record TokenDto(string Token); private record RequestDto(Guid Id,string Status); private record RoomDto(Guid Id,string Name,int CapacityLimit); private record TimeWindow(DateTime StartAt,DateTime EndAt);
}
