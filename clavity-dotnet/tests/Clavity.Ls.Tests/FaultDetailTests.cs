// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using Clavity.Ls;
using Xunit;

namespace Clavity.Ls.Tests;

// Issue #156: an agy_status call failed with {"exception":"FileNotFoundException","message":""} - nothing named the
// missing file, so the cause had to be guessed from timestamps. FaultDetail is the one place that turns an unexpected
// exception into a bounded, single-line, actionable description for the fault envelope and the event log.
public sealed class FaultDetailTests
{
    private static Exception Thrown(Func<Exception> make)
    {
        try { throw make(); } catch (Exception ex) { return ex; }
    }

    [Fact]
    public void An_empty_message_is_stated_rather_than_left_blank()
    {
        var d = FaultDetail.Describe(Thrown(() => new FileNotFoundException("")));
        Assert.Contains("FileNotFoundException", d);
        Assert.Contains("(no message)", d);
    }

    [Fact]
    public void A_file_exception_names_its_file()
    {
        var d = FaultDetail.Describe(Thrown(() => new FileNotFoundException("Could not load", "System.Net.Http.dll")));
        Assert.Contains("System.Net.Http.dll", d);
        Assert.Equal("System.Net.Http.dll", FaultDetail.FileNameOf(new FileNotFoundException("m", "System.Net.Http.dll")));
    }

    [Fact]
    public void A_file_load_exception_names_its_file_too()
    {
        Assert.Equal("Foo.dll", FaultDetail.FileNameOf(new FileLoadException("m", "Foo.dll")));
    }

    [Fact]
    public void A_very_long_file_name_is_cut_to_the_file_name_bound()
    {
        // The fault envelope emits this value as its own member, outside Describe's overall cap, so it needs its own.
        var name = new string('a', 5000);
        var got = FaultDetail.FileNameOf(new FileNotFoundException("m", name));
        Assert.Equal(new string('a', FaultDetail.MaxFileName), got);
    }

    [Fact]
    public void A_file_name_at_the_bound_is_kept_whole()
    {
        var name = new string('b', FaultDetail.MaxFileName);
        Assert.Equal(name, FaultDetail.FileNameOf(new FileLoadException("m", name)));
    }

    [Fact]
    public void A_cut_file_name_never_ends_on_half_of_a_surrogate_pair()
    {
        // The pair starts at the last char inside the bound and ends at the first outside it: a plain slice would keep the
        // high half alone, and the fault envelope would carry an unpaired surrogate.
        var name = new string('a', FaultDetail.MaxFileName - 1) + "\U0001F600tail";
        var got = FaultDetail.FileNameOf(new FileLoadException("m", name));
        Assert.Equal(new string('a', FaultDetail.MaxFileName - 1), got);
        Assert.False(char.IsHighSurrogate(got![^1]));
    }

    [Fact]
    public void A_very_long_load_exception_file_name_is_cut_to_the_bound_too()
    {
        var got = FaultDetail.FileNameOf(new FileLoadException("m", new string('b', 5000)));
        Assert.Equal(new string('b', FaultDetail.MaxFileName), got);
        Assert.Null(FaultDetail.FileNameOf(new FileLoadException("m", "   ")));
    }

    [Fact]
    public void A_long_file_name_is_cut_per_exception_in_Describe_so_the_rest_of_the_chain_survives()
    {
        // Without the per-exception cut a 5000-character name would use Describe's whole 1200-character budget: the closing
        // bracket, the inner cause and the stack frames would be sliced off.
        var ex = Thrown(() => new FileLoadException("outer", new string('F', 5000), new FileNotFoundException("inner", "Deep.dll")));
        var d = FaultDetail.Describe(ex);
        Assert.Contains("[file: " + new string('F', FaultDetail.MaxFileName) + "]", d);
        Assert.DoesNotContain(new string('F', FaultDetail.MaxFileName + 1), d);
        Assert.Contains("Deep.dll", d);
        Assert.Contains(nameof(FaultDetailTests), d);
        Assert.True(d.Length <= FaultDetail.MaxLength);
    }

    [Fact]
    public void Other_exceptions_and_blank_names_have_no_file_name()
    {
        Assert.Null(FaultDetail.FileNameOf(new InvalidOperationException("x")));
        Assert.Null(FaultDetail.FileNameOf(new FileNotFoundException("x")));
        Assert.Null(FaultDetail.FileNameOf(new FileNotFoundException("x", "")));
    }

    [Fact]
    public void The_throw_site_is_named_so_the_failing_call_is_identifiable()
    {
        var d = FaultDetail.Describe(Thrown(() => new InvalidOperationException("boom")));
        // The lambda that threw is in this class; its frame must survive into the detail.
        Assert.Contains(nameof(FaultDetailTests), d);
    }

    [Fact]
    public void The_inner_exception_chain_is_included_with_its_own_type_and_file()
    {
        var inner = new FileNotFoundException("inner msg", "Deep.dll");
        var d = FaultDetail.Describe(Thrown(() => new InvalidOperationException("outer msg", inner)));
        Assert.Contains("InvalidOperationException: outer msg", d);
        Assert.Contains("FileNotFoundException: inner msg", d);
        Assert.Contains("Deep.dll", d);
    }

    [Fact]
    public void The_description_is_one_line_and_bounded()
    {
        var huge = string.Join("\n", Enumerable.Repeat("line of a very long message", 2000));
        var d = FaultDetail.Describe(Thrown(() => new InvalidOperationException(huge)));
        Assert.DoesNotContain('\n', d);
        Assert.DoesNotContain('\r', d);
        Assert.True(d.Length <= FaultDetail.MaxLength, $"length {d.Length} exceeds {FaultDetail.MaxLength}");
    }

    [Fact]
    public void A_deep_inner_chain_is_bounded_in_depth()
    {
        Exception e = new InvalidOperationException("level-0");
        for (var i = 1; i < 50; i++) e = new InvalidOperationException("level-" + i, e);
        var d = FaultDetail.Describe(Thrown(() => e));
        Assert.True(d.Length <= FaultDetail.MaxLength);
        Assert.Contains("level-49", d);   // the outermost is always shown
    }

    // The two inner caps (MaxMessage, MaxChain) are each masked by the final MaxLength cut when a test only checks the total
    // length, so each is pinned with a fixture that defeats the OTHER guards: the thing the cap protects (the inner file and the
    // outer throw frame, both at the END of the line) must survive, which only the cap under test can arrange.
    [Fact]
    public void A_long_message_is_cut_per_exception_so_the_inner_file_and_the_outer_frame_survive()
    {
        var inner = new FileNotFoundException("inner msg", "Deep.dll");
        var d = FaultDetail.Describe(Thrown(() => new InvalidOperationException(new string('A', 2000), inner)));
        Assert.DoesNotContain(new string('A', 301), d);   // MaxMessage = 300 per exception
        Assert.Contains(new string('A', 300), d);
        Assert.Contains("Deep.dll", d);                   // the inner cause is still reached ...
        Assert.Contains(nameof(FaultDetailTests), d);     // ... and so is the outermost frame, after it
    }

    [Fact]
    public void The_chain_is_cut_at_four_exceptions_so_the_outer_frame_survives()
    {
        Exception e = new InvalidOperationException("level-0");
        for (var i = 1; i < 50; i++) e = new InvalidOperationException("level-" + i, e);
        var d = FaultDetail.Describe(Thrown(() => e));
        Assert.Contains("level-49", d);                   // the outermost
        Assert.Contains("level-46", d);                   // MaxChain = 4: the outermost plus three inner causes
        Assert.DoesNotContain("level-45", d);
        Assert.Contains(nameof(FaultDetailTests), d);     // the frames come after the chain, so a longer chain would push them past MaxLength
    }

    [Fact]
    public void An_exception_that_was_never_thrown_has_no_stack_and_still_describes()
    {
        var d = FaultDetail.Describe(new TimeoutException("slow"));
        Assert.Contains("TimeoutException: slow", d);
    }

    [Fact]
    public void The_message_free_form_carries_no_message_text_but_keeps_type_file_and_frame()
    {
        var ex = Thrown(() => new InvalidOperationException("SECRET-PROMPT-TEXT",
            new FileNotFoundException("INNER-SECRET", "Deep.dll")));
        var d = FaultDetail.Describe(ex, includeMessages: false);
        Assert.DoesNotContain("SECRET", d);
        Assert.Contains("InvalidOperationException", d);
        Assert.Contains("FileNotFoundException [file: Deep.dll]", d);
        Assert.Contains(nameof(FaultDetailTests), d);
    }
}
