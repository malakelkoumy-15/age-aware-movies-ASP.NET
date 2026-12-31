using System.Text.Json.Serialization;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Domain.Entities;
using IBT.Domain.Enums;

namespace IBT.Application.Features.Movies.DTOs;

// One film as the screens expect it. The names in quotes are the ones the old app used.
public record MovieDto
{
    public int Id { get; init; }                     // the MovieLens number
    public string Title { get; init; } = string.Empty;
    public string Year { get; init; } = string.Empty;
    public List<string> Genres { get; init; } = new();
    [JsonPropertyName("age_label")] public string AgeLabel { get; init; } = string.Empty;

    public string? Poster { get; init; }             // picture addresses and description from TMDb
    public string? Backdrop { get; init; }
    public string? Overview { get; init; }

    [JsonPropertyName("my_rating")] public string? MyRating { get; init; }   // "like", "dislike" or empty
    public double? Weight { get; init; }             // only filled on the My ratings page

    public static MovieDto From(Movie movie, RatingAction? myRating, PosterInfo art) => new()
    {
        Id = movie.MovieLensId,
        Title = movie.Title,
        Year = movie.Year,
        Genres = movie.Genres,
        AgeLabel = movie.AgeLabel,
        Poster = art.Poster,
        Backdrop = art.Backdrop,
        Overview = art.Overview,
        MyRating = myRating?.ToText()
    };
}

// One page of films to rate. The first page is number 0.
public record GridDto(int Page, int Pages, List<MovieDto> Items);
