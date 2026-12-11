using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LaudoDisco.App.Converters;

/// <summary>Verdadeiro: visivel; falso (ou nada): recolhido.</summary>
public sealed class VerdadeiroParaVisivel : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Falso: visivel; verdadeiro (ou nada): recolhido.</summary>
public sealed class FalsoParaVisivel : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is false ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Nulo ou texto vazio: recolhido; qualquer outra coisa: visivel.</summary>
public sealed class NuloParaRecolhido : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null or string { Length: 0 } ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Lista vazia: visivel (para o "Nada a apontar."); lista com itens, ou nada: recolhido.</summary>
public sealed class VaziaParaVisivel : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ICollection { Count: 0 } ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Lista com itens: visivel; vazia, ou nada: recolhido.</summary>
public sealed class ComItensParaVisivel : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ICollection { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
