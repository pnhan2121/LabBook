using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Tests.Infrastructure;

namespace LabBook.Tests.Integration;

public class AuthAndRoomTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task Register_then_call_me_with_returned_token()
    {
        var client = Api.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Le Van Cuong", "cuong@mail.com", "Password@1"));
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>(LabBookApiFactory.Json);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", LabBookApiFactory.Json);

        me!.Email.Should().Be("cuong@mail.com");
        me.Role.Should().Be(UserRole.Student);
    }

    [Fact]
    public async Task Response_never_contains_password_hash()
    {
        var client = Api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Seed.AnEmail, Seed.StudentPassword));
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().NotContainEquivalentOf("password");
        body.Should().NotContain("$2a$"); // tiền tố của hash BCrypt
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem_details()
    {
        var response = await Api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest(Seed.AnEmail, "Wrong@123"));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        problem.Detail.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task Admin_manages_rooms()
    {
        var admin = await LoginAsAdminAsync();

        var create = await admin.PostAsJsonAsync("/api/rooms",
            new CreateRoomRequest("Lab 501", "Epsilon", 25, RoomType.Lab, true), LabBookApiFactory.Json);
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var room = await create.Content.ReadFromJsonAsync<RoomResponse>(LabBookApiFactory.Json);
        create.Headers.Location!.AbsolutePath.Should().Be($"/api/rooms/{room!.Id}");

        var duplicate = await admin.PostAsJsonAsync("/api/rooms",
            new CreateRoomRequest("LAB 501", "Epsilon", 25, RoomType.Lab, true), LabBookApiFactory.Json);
        await duplicate.ShouldBeProblemAsync(HttpStatusCode.Conflict);

        (await admin.DeleteAsync($"/api/rooms/{room.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var list = await admin.GetFromJsonAsync<PagedResponse<RoomResponse>>("/api/rooms?pageSize=100", LabBookApiFactory.Json);
        list!.Items.Select(r => r.Id).Should().NotContain(room.Id);
    }

    [Fact]
    public async Task Room_list_supports_query_string_filters_and_validates_them()
    {
        var client = Api.CreateClient();

        var page = await client.GetFromJsonAsync<PagedResponse<RoomResponse>>(
            "/api/rooms?type=Lab&building=alpha&page=1&pageSize=1", LabBookApiFactory.Json);
        page!.Items.Should().ContainSingle().Which.Name.Should().Be("Lab 301");
        page.TotalCount.Should().Be(2);
        page.TotalPages.Should().Be(2);

        await (await client.GetAsync("/api/rooms?pageSize=101")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await client.GetAsync("/api/rooms?page=0")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unknown_room_returns_404_problem_details()
    {
        var response = await Api.CreateClient().GetAsync("/api/rooms/999");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        problem.Title.Should().Be("Room not found");
    }
}
