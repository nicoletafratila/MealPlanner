using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;

namespace Common.Pagination
{
    public static class FilterExtensions
    {
        public static Func<T, bool> ConvertFilterItemToFunc<T>(this FilterItem filter) =>
            BuildExpression<T>(filter, useStringComparisonOverloads: true).Compile();

        public static Expression<Func<T, bool>> ConvertFilterItemToExpression<T>(this FilterItem filter) =>
            BuildExpression<T>(filter, useStringComparisonOverloads: true);

        /// <summary>
        /// Like <see cref="ConvertFilterItemToExpression{T}"/>, but avoids the string.Equals/Contains/StartsWith/EndsWith
        /// overloads that take a <see cref="StringComparison"/>, since EF Core cannot translate those to SQL. Case
        /// sensitivity for string operators is delegated to the database's collation instead.
        /// </summary>
        public static Expression<Func<T, bool>> ConvertFilterItemToQueryableExpression<T>(this FilterItem filter) =>
            BuildExpression<T>(filter, useStringComparisonOverloads: false);

        public static IQueryable<T> ApplyFilters<T>(this IQueryable<T> source, IEnumerable<FilterItem>? filters)
        {
            ArgumentNullException.ThrowIfNull(source);

            if (filters is null)
                return source;

            foreach (var filter in filters)
                source = source.Where(filter.ConvertFilterItemToQueryableExpression<T>());

            return source;
        }

        private static Expression<Func<T, bool>> BuildExpression<T>(FilterItem filter, bool useStringComparisonOverloads)
        {
            ArgumentNullException.ThrowIfNull(filter);

            if (string.IsNullOrWhiteSpace(filter.PropertyName))
                throw new ArgumentException("PropertyName cannot be null or empty.", nameof(filter));

            var parameter = Expression.Parameter(typeof(T), "x");
            var member = PropertyPathExpression.Resolve(parameter, filter.PropertyName);
            var propertyType = member.Type;
            var underlyingType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
            bool isNullable = underlyingType != propertyType;

            object? filterValue = filter.Value;
            if (filterValue is JsonElement element)
            {
                filterValue = element.ValueKind switch
                {
                    JsonValueKind.String => element.GetString(),
                    JsonValueKind.Number => element.TryGetInt64(out var longValue) ? longValue : element.GetDouble(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.Null => null,
                    _ => throw new NotSupportedException($"Unsupported filter value kind {element.ValueKind}.")
                };
            }

            if (filterValue is not null && underlyingType != filterValue.GetType())
            {
                if (underlyingType.IsEnum && filterValue is string enumString)
                    filterValue = Enum.Parse(underlyingType, enumString, ignoreCase: true);
                else if (underlyingType == typeof(Guid) && filterValue is string guidString)
                    filterValue = Guid.Parse(guidString);
                else
                    filterValue = Convert.ChangeType(filterValue, underlyingType, CultureInfo.InvariantCulture);
            }

            var constant = isNullable && filterValue is not null
                ? Expression.Constant(filterValue, underlyingType)
                : Expression.Constant(filterValue, propertyType);

            var valueAccess = isNullable
                ? Expression.Property(member, nameof(Nullable<int>.Value))
                : (Expression)member;

            var hasValue = isNullable
                ? (Expression)Expression.Property(member, nameof(Nullable<int>.HasValue))
                : Expression.Constant(true);

            Expression body = filter.Operator switch
            {
                FilterOperator.Equals =>
                    propertyType == typeof(string)
                        ? BuildStringEquals(member, Expression.Constant(filterValue, propertyType), filter.StringComparison, useStringComparisonOverloads)
                        : isNullable
                            ? Expression.AndAlso(hasValue, Expression.Equal(valueAccess, constant))
                            : Expression.Equal(member, constant),

                FilterOperator.NotEquals =>
                    propertyType == typeof(string)
                        ? Expression.Not(BuildStringEquals(member, Expression.Constant(filterValue, propertyType), filter.StringComparison, useStringComparisonOverloads))
                        : isNullable
                            ? Expression.OrElse(Expression.Not(hasValue), Expression.NotEqual(valueAccess, constant))
                            : Expression.NotEqual(member, constant),

                FilterOperator.LessThan =>
                    isNullable
                        ? Expression.AndAlso(hasValue, Expression.LessThan(valueAccess, constant))
                        : Expression.LessThan(member, constant),

                FilterOperator.LessThanOrEquals =>
                    isNullable
                        ? Expression.AndAlso(hasValue, Expression.LessThanOrEqual(valueAccess, constant))
                        : Expression.LessThanOrEqual(member, constant),

                FilterOperator.GreaterThan =>
                    isNullable
                        ? Expression.AndAlso(hasValue, Expression.GreaterThan(valueAccess, constant))
                        : Expression.GreaterThan(member, constant),

                FilterOperator.GreaterThanOrEquals =>
                    isNullable
                        ? Expression.AndAlso(hasValue, Expression.GreaterThanOrEqual(valueAccess, constant))
                        : Expression.GreaterThanOrEqual(member, constant),

                FilterOperator.Contains =>
                    BuildStringMethodCall(member, Expression.Constant(filterValue, propertyType), nameof(string.Contains), filter.StringComparison, useStringComparisonOverloads),

                FilterOperator.StartsWith =>
                    BuildStringMethodCall(member, Expression.Constant(filterValue, propertyType), nameof(string.StartsWith), filter.StringComparison, useStringComparisonOverloads),

                FilterOperator.EndsWith =>
                    BuildStringMethodCall(member, Expression.Constant(filterValue, propertyType), nameof(string.EndsWith), filter.StringComparison, useStringComparisonOverloads),

                _ => throw new NotSupportedException($"Operator {filter.Operator} is not supported")
            };

            return Expression.Lambda<Func<T, bool>>(body, parameter);
        }

        private static BinaryExpression BuildStringEquals(
            MemberExpression member, ConstantExpression constant, StringComparison comparison, bool useStringComparisonOverloads)
        {
            if (member.Type != typeof(string))
                throw new NotSupportedException("Operator Equals with StringComparison is only supported for string properties.");
            if (constant.Value is null)
                throw new ArgumentException("Filter value for operator Equals cannot be null.");

            var notNull = Expression.NotEqual(member, Expression.Constant(null, typeof(string)));

            if (!useStringComparisonOverloads)
                return Expression.AndAlso(notNull, Expression.Equal(member, constant));

            var equalsMethod = typeof(string).GetMethod(nameof(string.Equals), [typeof(string), typeof(string), typeof(StringComparison)])
                ?? throw new InvalidOperationException("Could not find string.Equals(string, string, StringComparison) overload.");
            var call = Expression.Call(equalsMethod, member, constant, Expression.Constant(comparison));
            return Expression.AndAlso(notNull, call);
        }

        private static BinaryExpression BuildStringMethodCall(
            MemberExpression member, ConstantExpression constant, string methodName, StringComparison comparison, bool useStringComparisonOverloads)
        {
            if (member.Type != typeof(string))
                throw new NotSupportedException($"Operator {methodName} is only supported for string properties.");
            if (constant.Value is null)
                throw new ArgumentException($"Filter value for operator {methodName} cannot be null.");

            var notNull = Expression.NotEqual(member, Expression.Constant(null, typeof(string)));

            if (!useStringComparisonOverloads)
            {
                var plainMethod = typeof(string).GetMethod(methodName, [typeof(string)])
                    ?? throw new InvalidOperationException($"Could not find string.{methodName}(string) overload.");
                return Expression.AndAlso(notNull, Expression.Call(member, plainMethod, constant));
            }

            var method = typeof(string).GetMethod(methodName, [typeof(string), typeof(StringComparison)])
                ?? throw new InvalidOperationException($"Could not find string.{methodName}(string, StringComparison) overload.");
            var call = Expression.Call(member, method, constant, Expression.Constant(comparison));
            return Expression.AndAlso(notNull, call);
        }
    }
}
