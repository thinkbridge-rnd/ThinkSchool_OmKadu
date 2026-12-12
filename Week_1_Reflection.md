# Week 1 Reflection
# 1. What AI accelerated the most

- The biggest speed-up was the Day 3 tests, both unit and integration. Writing setup code, mocks and test cases by hand is slow, and AI cut that time a lot. It also helped with the EF Core migration. I had a few bugs I couldn't pin down, and it helped me trace them.
The most useful moment was the soft delete on quotes. I was only setting an IsDeleted flag, and I assumed that was enough. It wasn't, because deleted quotes still showed up in query results. The fix was a global query filter, 
    ```c#
    modelBuilder.Entity<Quote>().HasQueryFilter(q => !q.IsDeleted)
    ```
    Setting the flag hides nothing by itself. The filter makes sure every query respects it. AI helped me find this, and I understood why it was needed.

# 2. Where AI suggested something subtly wrong

- On Day 5, I had already created a resource group and a Container Apps environment in Piece 3. In Piece 4, azd wanted to create a new resource group and environment. Rather than let AI regenerate everything, I told it to reuse what already existed. That was the right call. I later found that a new Azure subscription limits how many resource groups you can create, so a second set would have failed or caused problems.
AI also tends to suggest the "clean" approach, such as creating everything fresh, without knowing what already exists in my account. It also adds things like Polly retries everywhere by default. A retry only makes sense for temporary failures such as timeouts or 503s. It doesn't help on a 401, and it can be risky on calls that aren't safe to repeat. I caught these by reading the suggestion and asking whether it fits my setup, not whether it looks correct in general.

# 3. My weakest competency and how I'll fix it

- My weakest area is .NET itself. Backend concepts that apply to any framework are fine for me, such as authentication, how JWT works, RBAC and authorization. The .NET-specific parts are harder. There are many framework features for specific jobs, and I can't remember them yet. Examples are:
dependency injection lifetimes (singleton, scoped, transient)
middleware order in the request pipeline
async/await in C#
EF Core change tracking
the options pattern for configuration
Before Week 2, I plan to get more hands-on with C# and .NET. I'll rebuild small pieces without AI first, then compare my version with AI's. I'll also keep a short notes file of the .NET features I run into, so I'm not looking them up again each time.

# 4. What surprised me about the pace

- The pace felt fast. The first one or two tasks each day were comfortable. After that, tasks took longer and the deadline pressure grew. AI helps, but by the end I understood some pieces fully and only partly understood others. I was moving faster than I was learning.
It was a relief that in most days one or two of the seven pieces were quick, like MCQs, config changes and checking outputs. Those gave me room to breathe. In Week 2, I want to leave a little time after each piece to understand what AI wrote before I move on.