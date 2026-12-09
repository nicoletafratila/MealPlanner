using System.Globalization;
using System.Text.Json;
using RecipeBook.Shared.Models;

namespace Common.Pagination.Tests
{
    [TestFixture]
    public class FilterExtensionsTests
    {
        private sealed record DateItem(DateTime? CreatedAt);
        private sealed record GuidItem(Guid CategoryId);

        [Test]
        public void ConvertFilterItemToFunc_Throws_When_Filter_Is_Null()
        {
            FilterItem? filter = null;

            Assert.That(
                () => filter!.ConvertFilterItemToFunc<RecipeModel>(),
                Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public void ConvertFilterItemToFunc_Throws_When_PropertyName_Is_Empty()
        {
            var filter = new FilterItem(
                propertyName: "",
                value: "1",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            Assert.That(
              () => filter.ConvertFilterItemToFunc<RecipeModel>(),
              Throws.TypeOf<ArgumentException>().With.Message.Contains("PropertyName cannot be null or empty."));
        }

        [Test]
        public void ConvertFilterItemToFunc_Throws_When_Property_Not_Found()
        {
            var filter = new FilterItem(
                propertyName: "DoesNotExist",
                value: "1",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            Assert.That(
                () => filter.ConvertFilterItemToFunc<RecipeModel>(),
                Throws.TypeOf<ArgumentException>()
                      .With.Message.Contains("DoesNotExist"));
        }

        [Test]
        public void Equals_Int_Works_With_Exact_Type()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategoryName = "a" },
                new RecipeModel { Name = "Jane", RecipeCategoryName = "b" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.RecipeCategoryName),
                value: "a",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).ToArray();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Has.Length.EqualTo(1));
                Assert.That(result[0].Name, Is.EqualTo("John"));
            }
        }

        [Test]
        public void Equals_Int_Works_With_Convertible_String_Value()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategoryName = "a" },
                new RecipeModel { Name = "Jane", RecipeCategoryName = "b" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.RecipeCategoryName),
                value: "b",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).ToArray();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Has.Length.EqualTo(1));
                Assert.That(result[0].Name, Is.EqualTo("Jane"));
            }
        }

        [Test]
        public void Equals_Enum_Works_With_String_Value_CaseInsensitive()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategoryName = "A" },
                new RecipeModel { Name = "Jane", RecipeCategoryName = "b" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.RecipeCategoryName),
                value: "a",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).ToArray();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Has.Length.EqualTo(1));
                Assert.That(result[0].Name, Is.EqualTo("John"));
            }
        }

        [Test]
        public void Contains_Works_CaseInsensitive_And_Ignores_Null_Values()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategoryName = "A" },
                new RecipeModel { Name = null, RecipeCategoryName = "b" },
                new RecipeModel { Name = "Joanna",  RecipeCategoryName = "c" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Name),
                value: "an",
                @operator: FilterOperator.Contains,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Name).ToArray();

            Assert.That(result, Is.EquivalentTo(["Joanna"]));
        }

        [Test]
        public void StartsWith_Works_CaseInsensitive()
        {
            var data = new[]
            {
                new RecipeModel { Name = "Alice" },
                new RecipeModel { Name = "alex" },
                new RecipeModel { Name = "Bob" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Name),
                value: "al",
                @operator: FilterOperator.StartsWith,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Name).ToArray();

            Assert.That(result, Is.EquivalentTo(["Alice", "alex"]));
        }

        [Test]
        public void EndsWith_Works_CaseInsensitive()
        {
            var data = new[]
            {
                new RecipeModel { Name = "Alice" },
                new RecipeModel { Name = "Nice" },
                new RecipeModel { Name = "Bob" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Name),
                value: "ice",
                @operator: FilterOperator.EndsWith,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Name).ToArray();

            Assert.That(result, Is.EquivalentTo(["Alice", "Nice"]));
        }

        [Test]
        public void NotEquals_String_FiltersCorrectly()
        {
            var data = new[]
            {
                new RecipeModel { Name = "Alice" },
                new RecipeModel { Name = "Bob" },
                new RecipeModel { Name = "Alice" }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Name),
                value: "Alice",
                @operator: FilterOperator.NotEquals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Name).ToArray();

            Assert.That(result, Is.EquivalentTo(["Bob"]));
        }

        [Test]
        public void GreaterThan_Int_FiltersCorrectly()
        {
            var data = new[]
            {
                new RecipeModel { Index = 1 },
                new RecipeModel { Index = 3 },
                new RecipeModel { Index = 5 }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: "3",
                @operator: FilterOperator.GreaterThan,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Index).ToArray();

            Assert.That(result, Is.EquivalentTo([5]));
        }

        [Test]
        public void GreaterThanOrEquals_Int_FiltersCorrectly()
        {
            var data = new[]
            {
                new RecipeModel { Index = 1 },
                new RecipeModel { Index = 3 },
                new RecipeModel { Index = 5 }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: "3",
                @operator: FilterOperator.GreaterThanOrEquals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Index).ToArray();

            Assert.That(result, Is.EquivalentTo([3, 5]));
        }

        [Test]
        public void LessThan_Int_FiltersCorrectly()
        {
            var data = new[]
            {
                new RecipeModel { Index = 1 },
                new RecipeModel { Index = 3 },
                new RecipeModel { Index = 5 }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: "3",
                @operator: FilterOperator.LessThan,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Index).ToArray();

            Assert.That(result, Is.EquivalentTo([1]));
        }

        [Test]
        public void LessThanOrEquals_Int_FiltersCorrectly()
        {
            var data = new[]
            {
                new RecipeModel { Index = 1 },
                new RecipeModel { Index = 3 },
                new RecipeModel { Index = 5 }
            };

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: "3",
                @operator: FilterOperator.LessThanOrEquals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Index).ToArray();

            Assert.That(result, Is.EquivalentTo([1, 3]));
        }

        [Test]
        public void GreaterThanOrEquals_NullableDateTime_ExcludesNulls_AndFiltersCorrectly()
        {
            var threshold = new DateTime(2026, 5, 10);
            var data = new[]
            {
                new DateItem(new DateTime(2026, 5, 9)),
                new DateItem(new DateTime(2026, 5, 10)),
                new DateItem(new DateTime(2026, 5, 11)),
                new DateItem(null)
            };

            var filter = new FilterItem(
                propertyName: nameof(DateItem.CreatedAt),
                value: threshold.ToString(),
                @operator: FilterOperator.GreaterThanOrEquals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<DateItem>();
            var result = data.Where(predicate).Select(x => x.CreatedAt).ToArray();

            Assert.That(result, Is.EquivalentTo(new DateTime?[]
            {
                new DateTime(2026, 5, 10),
                new DateTime(2026, 5, 11)
            }));
        }

        [Test]
        public void LessThan_NullableDateTime_ExcludesNulls_AndFiltersCorrectly()
        {
            var threshold = new DateTime(2026, 5, 18);
            var data = new[]
            {
                new DateItem(new DateTime(2026, 5, 10)),
                new DateItem(new DateTime(2026, 5, 18)),
                new DateItem(new DateTime(2026, 5, 20)),
                new DateItem(null)
            };

            var filter = new FilterItem(
                propertyName: nameof(DateItem.CreatedAt),
                value: threshold.ToString(),
                @operator: FilterOperator.LessThan,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<DateItem>();
            var result = data.Where(predicate).Select(x => x.CreatedAt).ToArray();

            Assert.That(result, Is.EquivalentTo(new DateTime?[] { new DateTime(2026, 5, 10) }));
        }

        [Test]
        public void GreaterThanOrEquals_NullableDateTime_UsesInvariantCulture_RegardlessOfAmbientCurrentCulture()
        {
            // Regression test: Convert.ChangeType used to rely on the ambient CultureInfo.CurrentCulture
            // to parse the filter value. When the app's localization feature made CurrentCulture follow
            // the UI language, a value formatted under one culture (e.g. en-US/invariant) could no longer
            // be parsed under a different ambient culture (e.g. ro-RO), throwing a FormatException. The
            // fix makes this parsing explicitly invariant, independent of whatever CurrentCulture happens
            // to be active when the filter runs.
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("ro-RO");

                var threshold = new DateTime(2026, 12, 14);
                var data = new[]
                {
                    new DateItem(new DateTime(2026, 12, 13)),
                    new DateItem(new DateTime(2026, 12, 14)),
                    new DateItem(new DateTime(2026, 12, 15))
                };

                var filter = new FilterItem(
                    propertyName: nameof(DateItem.CreatedAt),
                    value: threshold.ToString(CultureInfo.InvariantCulture),
                    @operator: FilterOperator.GreaterThanOrEquals,
                    stringComparison: StringComparison.OrdinalIgnoreCase);

                Func<DateItem, bool>? predicate = null;
                Assert.That(() => predicate = filter.ConvertFilterItemToFunc<DateItem>(), Throws.Nothing);

                var result = data.Where(predicate!).Select(x => x.CreatedAt).ToArray();
                Assert.That(result, Is.EquivalentTo(new DateTime?[]
                {
                    new DateTime(2026, 12, 14),
                    new DateTime(2026, 12, 15)
                }));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public void UnsupportedOperator_Throws_NotSupportedException()
        {
            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: "1",
                @operator: (FilterOperator)999,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            Assert.That(
                () => filter.ConvertFilterItemToFunc<RecipeModel>(),
                Throws.TypeOf<NotSupportedException>());
        }

        [Test]
        public void String_Operator_On_NonString_Property_Throws()
        {
            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: "3",
                @operator: FilterOperator.Contains,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            Assert.That(
                () => filter.ConvertFilterItemToFunc<RecipeModel>(),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("only supported for string properties"));
        }

        [Test]
        public void String_Operator_With_Null_Value_Throws()
        {
            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Name),
                value: null,
                @operator: FilterOperator.Contains,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            Assert.That(
                () => filter.ConvertFilterItemToFunc<RecipeModel>(),
                Throws.TypeOf<ArgumentException>()
                      .With.Message.Contains("cannot be null"));
        }

        [Test]
        public void Equals_Guid_Works_With_String_Value()
        {
            var matchingId = Guid.NewGuid();
            var data = new[]
            {
                new GuidItem(matchingId),
                new GuidItem(Guid.NewGuid())
            };

            var filter = new FilterItem(
                propertyName: nameof(GuidItem.CategoryId),
                value: matchingId.ToString(),
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<GuidItem>();
            var result = data.Where(predicate).ToArray();

            Assert.That(result, Has.Length.EqualTo(1));
            Assert.That(result[0].CategoryId, Is.EqualTo(matchingId));
        }

        [Test]
        public void Equals_Guid_Works_With_JsonElement_StringValue()
        {
            // Reproduces a FilterItem.Value deserialized from a [FromBody] request via
            // System.Text.Json, which boxes an object-typed property as a JsonElement
            // instead of a plain string.
            var matchingId = Guid.NewGuid();
            var data = new[]
            {
                new GuidItem(matchingId),
                new GuidItem(Guid.NewGuid())
            };

            using var document = JsonDocument.Parse($"\"{matchingId}\"");
            var filter = new FilterItem(
                propertyName: nameof(GuidItem.CategoryId),
                value: document.RootElement,
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<GuidItem>();
            var result = data.Where(predicate).ToArray();

            Assert.That(result, Has.Length.EqualTo(1));
            Assert.That(result[0].CategoryId, Is.EqualTo(matchingId));
        }

        [Test]
        public void GreaterThan_Int_Works_With_JsonElement_NumberValue()
        {
            var data = new[]
            {
                new RecipeModel { Index = 1 },
                new RecipeModel { Index = 3 },
                new RecipeModel { Index = 5 }
            };

            using var document = JsonDocument.Parse("3");
            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Index),
                value: document.RootElement,
                @operator: FilterOperator.GreaterThan,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).Select(x => x.Index).ToArray();

            Assert.That(result, Is.EquivalentTo([5]));
        }

        [Test]
        public void ConvertFilterItemToQueryableExpression_Equals_MatchesOverIQueryable()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategoryName = "a" },
                new RecipeModel { Name = "Jane", RecipeCategoryName = "b" }
            }.AsQueryable();

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.RecipeCategoryName),
                value: "a",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var result = data.Where(filter.ConvertFilterItemToQueryableExpression<RecipeModel>()).ToArray();

            Assert.That(result, Has.Length.EqualTo(1));
            Assert.That(result[0].Name, Is.EqualTo("John"));
        }

        [Test]
        public void ConvertFilterItemToQueryableExpression_Contains_MatchesOverIQueryable()
        {
            var data = new[]
            {
                new RecipeModel { Name = "Alice" },
                new RecipeModel { Name = "Bob" }
            }.AsQueryable();

            var filter = new FilterItem(
                propertyName: nameof(RecipeModel.Name),
                value: "lic",
                @operator: FilterOperator.Contains,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var result = data.Where(filter.ConvertFilterItemToQueryableExpression<RecipeModel>()).ToArray();

            Assert.That(result.Select(x => x.Name), Is.EquivalentTo(["Alice"]));
        }

        [Test]
        public void ApplyFilters_NullFilters_ReturnsSourceUnchanged()
        {
            var data = new[] { new RecipeModel { Name = "Alice" }, new RecipeModel { Name = "Bob" } }.AsQueryable();

            var result = data.ApplyFilters(null).ToArray();

            Assert.That(result.Select(x => x.Name), Is.EquivalentTo(["Alice", "Bob"]));
        }

        [Test]
        public void ConvertFilterItemToFunc_Works_With_Nested_PropertyPath()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategory = new() { Name = "Breakfast" } },
                new RecipeModel { Name = "Jane", RecipeCategory = new() { Name = "Dinner" } }
            };

            var filter = new FilterItem(
                propertyName: "RecipeCategory.Name",
                value: "Breakfast",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var predicate = filter.ConvertFilterItemToFunc<RecipeModel>();
            var result = data.Where(predicate).ToArray();

            Assert.That(result, Has.Length.EqualTo(1));
            Assert.That(result[0].Name, Is.EqualTo("John"));
        }

        [Test]
        public void ConvertFilterItemToFunc_Throws_When_Nested_Segment_Not_Found()
        {
            var filter = new FilterItem(
                propertyName: "RecipeCategory.DoesNotExist",
                value: "a",
                @operator: FilterOperator.Equals,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            Assert.That(
                () => filter.ConvertFilterItemToFunc<RecipeModel>(),
                Throws.TypeOf<ArgumentException>()
                      .With.Message.Contains("DoesNotExist"));
        }

        [Test]
        public void ConvertFilterItemToQueryableExpression_Works_With_Nested_PropertyPath_Over_IQueryable()
        {
            var data = new[]
            {
                new RecipeModel { Name = "John", RecipeCategory = new() { Name = "Breakfast" } },
                new RecipeModel { Name = "Jane", RecipeCategory = new() { Name = "Dinner" } }
            }.AsQueryable();

            var filter = new FilterItem(
                propertyName: "RecipeCategory.Name",
                value: "inner",
                @operator: FilterOperator.Contains,
                stringComparison: StringComparison.OrdinalIgnoreCase);

            var result = data.Where(filter.ConvertFilterItemToQueryableExpression<RecipeModel>()).ToArray();

            Assert.That(result.Select(x => x.Name), Is.EquivalentTo(["Jane"]));
        }

        [Test]
        public void ApplyFilters_MultipleFilters_AppliesEachAsAnd()
        {
            var data = new[]
            {
                new RecipeModel { Name = "Alice", RecipeCategoryName = "a" },
                new RecipeModel { Name = "Alicia", RecipeCategoryName = "b" },
                new RecipeModel { Name = "Bob", RecipeCategoryName = "a" }
            }.AsQueryable();

            var filters = new[]
            {
                new FilterItem(nameof(RecipeModel.Name), "Ali", FilterOperator.StartsWith),
                new FilterItem(nameof(RecipeModel.RecipeCategoryName), "a", FilterOperator.Equals)
            };

            var result = data.ApplyFilters(filters).ToArray();

            Assert.That(result.Select(x => x.Name), Is.EquivalentTo(["Alice"]));
        }
    }
}