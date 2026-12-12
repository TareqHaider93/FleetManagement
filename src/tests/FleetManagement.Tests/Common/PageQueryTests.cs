using FleetManagement.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace FleetManagement.Tests.Common;

/// <summary>
/// The paging reader, without a database.
/// </summary>
/// <remarks>
/// The reader is the only place a bad page is refused, so it is tested on its own rather
/// than only through an endpoint. An endpoint test proves the refusal reaches the client;
/// this proves the refusal is the same everywhere, which is the point of having one reader.
/// </remarks>
public class PageQueryTests
{
    private static readonly string[] AllowedSorts = ["name", "createdAt", "id"];

    // AC21.1 — a request without paging parameters takes the default page.
    [Fact]
    public void a_request_without_paging_parameters_takes_the_default_page()
    {
        var request = PageQuery.Read(null, null, null, null, AllowedSorts);

        request.Page.Should().Be(1);
        request.PageSize.Should().Be(PageRequest.DefaultPageSize);
        request.SortBy.Should().BeNull();
        request.Direction.Should().Be(SortDirection.Ascending);
    }

    // AC21.1 — the page is one-based, so the first page is 1 and not 0.
    [Fact]
    public void the_first_page_is_one()
    {
        var request = PageQuery.Read(1, 10, null, null, AllowedSorts);

        request.Page.Should().Be(1);
        request.Skip.Should().Be(0);
    }

    // AC21.1 — the skip is the page's offset, so page 3 of 20 rows starts at row 40.
    [Fact]
    public void the_skip_is_the_pages_offset()
    {
        var request = PageQuery.Read(3, 20, null, null, AllowedSorts);

        request.Skip.Should().Be(40);
    }

    // AC21.2 — an undeclared sort field is refused, and the refusal names it.
    [Fact]
    public void an_undeclared_sort_field_is_refused_and_named()
    {
        var refusal = Assert.Throws<ApiException>(
            () => PageQuery.Read(null, null, "phoneNumber", null, AllowedSorts));

        refusal.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        refusal.ErrorResponse.Errors[0].Field.Should().Be("sortBy");
        refusal.ErrorResponse.Errors[0].Message.Should().Contain("phoneNumber");
    }

    // AC21.2 — a declared sort field is accepted.
    [Fact]
    public void a_declared_sort_field_is_accepted()
    {
        var request = PageQuery.Read(null, null, "name", null, AllowedSorts);

        request.SortBy.Should().Be("name");
    }

    // AC21.2 — the sort direction is read in the API's own spelling.
    [Theory]
    [InlineData("asc", SortDirection.Ascending)]
    [InlineData("ascending", SortDirection.Ascending)]
    [InlineData("desc", SortDirection.Descending)]
    [InlineData("descending", SortDirection.Descending)]
    [InlineData("DESC", SortDirection.Descending)]
    public void the_sort_direction_is_read_in_the_api_own_spelling(string written, SortDirection expected)
    {
        PageQuery.ReadDirection(written).Should().Be(expected);
    }

    // AC21.2 — a direction that is neither ascending nor descending is refused rather than
    // folded into ascending: a caller who asked for descending and got ascending would not
    // know the data was ordered the wrong way.
    [Fact]
    public void an_unknown_sort_direction_is_refused_and_named()
    {
        var refusal = Assert.Throws<ApiException>(() => PageQuery.ReadDirection("sideways"));

        refusal.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        refusal.ErrorResponse.Errors[0].Field.Should().Be("direction");
    }

    // AC21.1 — a page of zero is refused: there is no page zero.
    [Fact]
    public void a_page_of_zero_is_refused_and_named()
    {
        var refusal = Assert.Throws<ApiException>(() => PageQuery.Read(0, null, null, null, AllowedSorts));

        refusal.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        refusal.ErrorResponse.Errors[0].Field.Should().Be("page");
    }

    // AC21.1 — a page size outside the bounds is refused and named.
    [Fact]
    public void a_page_size_outside_the_bounds_is_refused_and_named()
    {
        var tooBig = Assert.Throws<ApiException>(
            () => PageQuery.Read(null, PageRequest.MaxPageSize + 1, null, null, AllowedSorts));

        tooBig.ErrorResponse.Errors[0].Field.Should().Be("pageSize");

        var tooSmall = Assert.Throws<ApiException>(() => PageQuery.Read(null, 0, null, null, AllowedSorts));

        tooSmall.ErrorResponse.Errors[0].Field.Should().Be("pageSize");
    }

    // AC21.3 — a filter that is not on the list is refused and named, rather than silently
    // matching nothing: "no results" and "your filter was garbage" are different answers.
    [Fact]
    public void an_undeclared_filter_is_refused_and_named()
    {
        var query = new[] { 1, 2, 3 }.AsQueryable();
        var map = new FilterMap<int>(new Dictionary<string, FilterSpec<int>>());

        var refusal = Assert.Throws<ApiException>(
            () => query.ApplyFilters(new Dictionary<string, string?> { ["isActive"] = "true" }, map));

        refusal.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        refusal.ErrorResponse.Errors[0].Field.Should().Be("isActive");
    }

    // AC21.3 — a filter value that cannot be read is refused and named.
    [Fact]
    public void a_filter_value_that_cannot_be_read_is_refused_and_named()
    {
        var query = new[] { 1, 2, 3 }.AsQueryable();
        var map = new FilterMap<int>(new Dictionary<string, FilterSpec<int>>
        {
            ["isActive"] = FilterSpec<int>.Of(
                "isActive",
                value => bool.TryParse(value, out var parsed) ? (Parsed: true, Value: parsed ? 1 : 0) : (Parsed: false, Value: 0),
                parsed => item => item == parsed)
        });

        var refusal = Assert.Throws<ApiException>(
            () => query.ApplyFilters(new Dictionary<string, string?> { ["isActive"] = "maybe" }, map));

        refusal.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        refusal.ErrorResponse.Errors[0].Field.Should().Be("isActive");
    }

    // AC21.3 — a filter that can be read narrows the query.
    [Fact]
    public void a_filter_that_can_be_read_narrows_the_query()
    {
        var query = new[] { 1, 2, 3 }.AsQueryable();
        var map = new FilterMap<int>(new Dictionary<string, FilterSpec<int>>
        {
            ["atLeast"] = FilterSpec<int>.Of(
                "atLeast",
                value => int.TryParse(value, out var parsed) ? (Parsed: true, Value: parsed) : (Parsed: false, Value: 0),
                parsed => item => item >= parsed)
        });

        var filtered = query.ApplyFilters(new Dictionary<string, string?> { ["atLeast"] = "2" }, map);

        // "At least 2" keeps 2 and 3 and drops 1.
        filtered.Should().BeEquivalentTo(new[] { 2, 3 });
    }

    // The total pages are computed, so a caller paging to the end knows how many pages there
    // are — and an empty result reports zero pages rather than one empty page.
    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(100, 20, 5)]
    public void the_total_pages_are_computed(int totalCount, int pageSize, int expected)
    {
        var page = PageResult<int>.Of([], 1, pageSize, totalCount);

        page.TotalPages.Should().Be(expected);
        page.TotalCount.Should().Be(totalCount);
    }
}
