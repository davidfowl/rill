#:property PublishAot=false
#:property UseSharedCompilation=false
using System.Security.Cryptography;

// Fix four AB and four BA pairs. Reveal the random salt and order after timing.
Span<char> labels = stackalloc char[8];
"AAAABBBB".CopyTo(labels);
RandomNumberGenerator.Shuffle(labels);
Console.WriteLine(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)));
Console.WriteLine(labels);
